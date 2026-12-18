using System.Data.Common;
using Microsoft.Data.Sqlite;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Volo.Abp;

namespace Supportal.TargetDatabases.Providers.Sqlite;

public class SqliteDialect : ISqlDialect
{
    public string ParameterPrefix => "@";
    public char LikeEscapeCharacter => '\\';

    public string QuoteIdentifier(string identifier)
    {
        SqlIdentifier.Ensure(identifier, nameof(identifier));
        return "\"" + identifier.Replace("\"", "\"\"") + "\"";
    }

    public string QualifiedTableName(string schema, string table) => QuoteIdentifier(schema) + "." + QuoteIdentifier(table);

    public string ApplyPaging(string orderedSelect, string skipParameter, string takeParameter) =>
        $"{orderedSelect} LIMIT {takeParameter} OFFSET {skipParameter}";
}

/// <summary>
/// SQLite adapter for local development and automated tests (multiple isolated target databases without a server).
/// Not production-ready: the resolver refuses it for production contexts. Registered only when
/// <see cref="SupportalTargetDatabaseOptions.EnableSqliteProvider"/> is set.
/// </summary>
public class SqliteDatabaseProvider : IDatabaseProvider
{
    public DatabaseProviderType ProviderType => DatabaseProviderType.Sqlite;
    public virtual bool IsProductionReady => false;
    public bool SupportsStoredProcedures => false;
    public ISqlDialect Dialect { get; } = new SqliteDialect();

    public DbConnection CreateConnection(string connectionString, ResolvedDatabaseContext context)
    {
        SqliteConnectionStringBuilder builder;
        try
        {
            builder = new SqliteConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException)
        {
            throw new BusinessException(SupportalErrorCodes.SecretReferenceInvalid);
        }

        builder.DefaultTimeout = context.CommandTimeoutSeconds;
        builder.ForeignKeys = true;
        // Read connections are opened read-only at the engine level.
        builder.Mode = context.Intent == DatabaseAccessIntent.Read ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWrite;
        return new SqliteConnection(builder.ConnectionString);
    }

    public async Task PrepareReadOnlyAsync(DbConnection connection, DbTransaction transaction, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA query_only = 1;";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<string?> GetServerVersionAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 'SQLite ' || sqlite_version()";
        return (await command.ExecuteScalarAsync(cancellationToken))?.ToString();
    }

    public Task<IReadOnlyList<string>> GetSchemasAsync(DbConnection connection, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>(new[] { "main" });

    public async Task<IReadOnlyList<DiscoveredObject>> GetObjectsAsync(DbConnection connection, string? schema, CancellationToken cancellationToken)
    {
        if (schema != null && schema != "main")
        {
            return Array.Empty<DiscoveredObject>();
        }

        var result = new List<DiscoveredObject>();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT name, type FROM sqlite_master WHERE type IN ('table', 'view') AND name NOT LIKE 'sqlite_%' ORDER BY name";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new DiscoveredObject("main", reader.GetString(0), reader.GetString(1) == "view" ? DatabaseObjectType.View : DatabaseObjectType.Table));
        }

        return result;
    }

    public async Task<DiscoveredTable?> DescribeTableAsync(DbConnection connection, string schema, string table, CancellationToken cancellationToken)
    {
        if (schema != "main")
        {
            return null;
        }

        SqlIdentifier.Ensure(table, nameof(table));
        string? type;
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT type FROM sqlite_master WHERE name = @name AND type IN ('table', 'view')";
            command.Parameters.Add(new SqliteParameter("@name", table));
            type = (await command.ExecuteScalarAsync(cancellationToken))?.ToString();
        }

        if (type == null)
        {
            return null;
        }

        var columns = new List<DiscoveredColumn>();
        var pk = new List<(int Order, string Name)>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT cid, name, type, \"notnull\", pk FROM pragma_table_info(@name) ORDER BY cid";
            command.Parameters.Add(new SqliteParameter("@name", table));
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var name = reader.GetString(1);
                var declared = reader.IsDBNull(2) ? "" : reader.GetString(2);
                var pkOrder = reader.GetInt32(4);
                if (pkOrder > 0)
                {
                    pk.Add((pkOrder, name));
                }

                columns.Add(new DiscoveredColumn(
                    name,
                    string.IsNullOrEmpty(declared) ? "ANY" : declared,
                    MapKind(declared),
                    null,
                    reader.GetInt32(3) == 0 && pkOrder == 0,
                    false,
                    false,
                    reader.GetInt32(0) + 1));
            }
        }

        // A single INTEGER PRIMARY KEY column is an alias of the rowid: values are generated by the engine.
        if (pk.Count == 1)
        {
            var keyColumn = columns.First(c => c.Name == pk[0].Name);
            if (string.Equals(keyColumn.DataType, "INTEGER", StringComparison.OrdinalIgnoreCase))
            {
                columns[columns.IndexOf(keyColumn)] = keyColumn with { IsIdentity = true };
            }
        }

        var foreignKeys = new List<DiscoveredForeignKey>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT id, \"table\", \"from\", \"to\" FROM pragma_foreign_key_list(@name) ORDER BY id, seq";
            command.Parameters.Add(new SqliteParameter("@name", table));
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var groups = new Dictionary<long, (string RefTable, List<string> From, List<string> To)>();
            while (await reader.ReadAsync(cancellationToken))
            {
                var id = reader.GetInt64(0);
                if (!groups.TryGetValue(id, out var g))
                {
                    g = (reader.GetString(1), new List<string>(), new List<string>());
                    groups[id] = g;
                }

                g.From.Add(reader.GetString(2));
                g.To.Add(reader.IsDBNull(3) ? "rowid" : reader.GetString(3));
            }

            foreignKeys.AddRange(groups.Select(kv => new DiscoveredForeignKey($"fk_{table}_{kv.Key}", kv.Value.From, "main", kv.Value.RefTable, kv.Value.To)));
        }

        return new DiscoveredTable(
            "main",
            table,
            type == "view" ? DatabaseObjectType.View : DatabaseObjectType.Table,
            columns,
            pk.OrderBy(p => p.Order).Select(p => p.Name).ToList(),
            foreignKeys);
    }

    public Exception TranslateException(Exception exception) => exception switch
    {
        BusinessException => exception,
        OperationCanceledException => new TargetDatabaseException(SupportalErrorCodes.TargetDatabaseTimeout, "The operation was cancelled or timed out.", exception),
        SqliteException { SqliteErrorCode: 19 } => new TargetDatabaseException(SupportalErrorCodes.TargetDatabaseConstraint, "a constraint was violated", exception),
        SqliteException { SqliteErrorCode: 14 } => new TargetDatabaseException(SupportalErrorCodes.TargetDatabaseUnavailable, "The database file could not be opened.", exception),
        SqliteException sqlite => new TargetDatabaseException(SupportalErrorCodes.TargetDatabaseError, $"SQLite error {sqlite.SqliteErrorCode}.", exception),
        _ => new TargetDatabaseException(SupportalErrorCodes.TargetDatabaseError, "Unexpected database error.", exception)
    };

    public bool IsTransient(Exception exception) => exception is SqliteException { SqliteErrorCode: 5 or 6 };

    public bool IsAuthenticationFailure(Exception exception) => false;

    public static ColumnDataKind MapKind(string declaredType)
    {
        var t = declaredType.ToUpperInvariant();
        if (t.Contains("INT"))
        {
            return t.Contains("BIG") ? ColumnDataKind.Int64 : ColumnDataKind.Int64;
        }

        if (t.Contains("CHAR") || t.Contains("CLOB") || t.Contains("TEXT"))
        {
            return ColumnDataKind.String;
        }

        if (t.Contains("BLOB"))
        {
            return ColumnDataKind.Binary;
        }

        if (t.Contains("REAL") || t.Contains("FLOA") || t.Contains("DOUB"))
        {
            return ColumnDataKind.Double;
        }

        if (t.Contains("BOOL"))
        {
            return ColumnDataKind.Boolean;
        }

        if (t.Contains("DATE") || t.Contains("TIME"))
        {
            return ColumnDataKind.DateTime;
        }

        if (t.Contains("GUID") || t.Contains("UUID"))
        {
            return ColumnDataKind.Guid;
        }

        if (t.Contains("DEC") || t.Contains("NUM"))
        {
            return ColumnDataKind.Decimal;
        }

        return ColumnDataKind.String;
    }
}
