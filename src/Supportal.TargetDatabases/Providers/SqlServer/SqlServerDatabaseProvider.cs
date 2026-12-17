using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace Supportal.TargetDatabases.Providers.SqlServer;

/// <summary>Microsoft SQL Server adapter (the first production-ready provider).</summary>
[ExposeServices(typeof(IDatabaseProvider))]
public class SqlServerDatabaseProvider : IDatabaseProvider, ISingletonDependency
{
    private static readonly int[] TransientErrors = { 1205, 4060, 40197, 40501, 40613, 49918, 49919, 49920, 10928, 10929, 10053, 10054, 10060, 233, 64, -2 };
    private static readonly int[] ConstraintErrors = { 547, 2601, 2627, 515, 8152, 2628 };
    private static readonly int[] UnavailableErrors = { 53, 4060, 18456, 18452, 40613, 10060, 10061, 233, -1 };

    private readonly SupportalTargetDatabaseOptions _options;

    public SqlServerDatabaseProvider(IOptions<SupportalTargetDatabaseOptions> options)
    {
        _options = options.Value;
    }

    public DatabaseProviderType ProviderType => DatabaseProviderType.SqlServer;
    public bool IsProductionReady => true;
    public bool SupportsStoredProcedures => true;
    public ISqlDialect Dialect { get; } = new SqlServerDialect();

    public DbConnection CreateConnection(string connectionString, ResolvedDatabaseContext context)
    {
        SqlConnectionStringBuilder builder;
        try
        {
            builder = new SqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException)
        {
            throw new BusinessException(SupportalErrorCodes.SecretReferenceInvalid);
        }

        builder.ApplicationName = $"Supportal:{context.Code}";
        builder.ConnectTimeout = context.ConnectionTimeoutSeconds;
        builder.PersistSecurityInfo = false;
        builder.MultipleActiveResultSets = false;
        builder.Pooling = true;
        if (_options.RequireEncryptedConnections)
        {
            builder.Encrypt = SqlConnectionEncryptOption.Mandatory;
        }

        // Lets availability groups route reads to a secondary replica when one is configured.
        builder.ApplicationIntent = context.Intent == DatabaseAccessIntent.Read ? ApplicationIntent.ReadOnly : ApplicationIntent.ReadWrite;

        return new SqlConnection(builder.ConnectionString);
    }

    public async Task PrepareReadOnlyAsync(DbConnection connection, DbTransaction transaction, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SET XACT_ABORT ON; SET LOCK_TIMEOUT 10000; SET DEADLOCK_PRIORITY LOW;";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<string?> GetServerVersionAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(128)) + N' ' + CAST(SERVERPROPERTY('Edition') AS nvarchar(128))";
        return (await command.ExecuteScalarAsync(cancellationToken))?.ToString();
    }

    public async Task<IReadOnlyList<string>> GetSchemasAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        const string sql = @"SELECT s.name FROM sys.schemas s
WHERE s.name NOT IN ('sys', 'INFORMATION_SCHEMA', 'guest') AND s.schema_id < 16384
ORDER BY s.name";
        var result = new List<string>();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(reader.GetString(0));
        }

        return result;
    }

    public async Task<IReadOnlyList<DiscoveredObject>> GetObjectsAsync(DbConnection connection, string? schema, CancellationToken cancellationToken)
    {
        const string sql = @"SELECT TABLE_SCHEMA, TABLE_NAME, TABLE_TYPE FROM INFORMATION_SCHEMA.TABLES
WHERE (@schema IS NULL OR TABLE_SCHEMA = @schema)
ORDER BY TABLE_SCHEMA, TABLE_NAME";
        var result = new List<DiscoveredObject>();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@schema", (object?)schema ?? DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new DiscoveredObject(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2) == "VIEW" ? DatabaseObjectType.View : DatabaseObjectType.Table));
        }

        return result;
    }

    public async Task<DiscoveredTable?> DescribeTableAsync(DbConnection connection, string schema, string table, CancellationToken cancellationToken)
    {
        SqlIdentifier.Ensure(schema, nameof(schema));
        SqlIdentifier.Ensure(table, nameof(table));

        DatabaseObjectType objectType;
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT o.type FROM sys.objects o WHERE o.object_id = OBJECT_ID(QUOTENAME(@schema) + '.' + QUOTENAME(@table)) AND o.type IN ('U', 'V')";
            AddParameter(command, "@schema", schema);
            AddParameter(command, "@table", table);
            var type = (await command.ExecuteScalarAsync(cancellationToken))?.ToString()?.Trim();
            if (type == null)
            {
                return null;
            }

            objectType = type == "V" ? DatabaseObjectType.View : DatabaseObjectType.Table;
        }

        var columns = new List<DiscoveredColumn>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = @"SELECT c.name, t.name AS type_name, c.max_length, c.precision, c.scale, c.is_nullable, c.is_identity, c.is_computed, c.column_id
FROM sys.columns c
JOIN sys.types t ON c.user_type_id = t.user_type_id
WHERE c.object_id = OBJECT_ID(QUOTENAME(@schema) + '.' + QUOTENAME(@table))
ORDER BY c.column_id";
            AddParameter(command, "@schema", schema);
            AddParameter(command, "@table", table);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var typeName = reader.GetString(1);
                int maxLength = reader.GetInt16(2);
                int? length = typeName is "nvarchar" or "nchar"
                    ? (maxLength < 0 ? null : maxLength / 2)
                    : typeName is "varchar" or "char" or "varbinary" or "binary" ? (maxLength < 0 ? null : maxLength) : null;
                var displayType = length.HasValue ? $"{typeName}({length})" : maxLength < 0 ? $"{typeName}(max)" : typeName;
                columns.Add(new DiscoveredColumn(
                    reader.GetString(0),
                    displayType,
                    MapKind(typeName),
                    length,
                    reader.GetBoolean(5),
                    reader.GetBoolean(6),
                    reader.GetBoolean(7) || typeName is "timestamp" or "rowversion",
                    reader.GetInt32(8)));
            }
        }

        var primaryKey = new List<string>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = @"SELECT c.name
FROM sys.indexes i
JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
WHERE i.object_id = OBJECT_ID(QUOTENAME(@schema) + '.' + QUOTENAME(@table)) AND i.is_primary_key = 1
ORDER BY ic.key_ordinal";
            AddParameter(command, "@schema", schema);
            AddParameter(command, "@table", table);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                primaryKey.Add(reader.GetString(0));
            }
        }

        var foreignKeys = new Dictionary<string, (List<string> Cols, string RefSchema, string RefTable, List<string> RefCols)>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = @"SELECT fk.name, pc.name, rs.name, rt.name, rc.name
FROM sys.foreign_keys fk
JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
JOIN sys.columns pc ON pc.object_id = fkc.parent_object_id AND pc.column_id = fkc.parent_column_id
JOIN sys.tables rt ON rt.object_id = fkc.referenced_object_id
JOIN sys.schemas rs ON rs.schema_id = rt.schema_id
JOIN sys.columns rc ON rc.object_id = fkc.referenced_object_id AND rc.column_id = fkc.referenced_column_id
WHERE fk.parent_object_id = OBJECT_ID(QUOTENAME(@schema) + '.' + QUOTENAME(@table))
ORDER BY fk.name, fkc.constraint_column_id";
            AddParameter(command, "@schema", schema);
            AddParameter(command, "@table", table);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var name = reader.GetString(0);
                if (!foreignKeys.TryGetValue(name, out var fk))
                {
                    fk = (new List<string>(), reader.GetString(2), reader.GetString(3), new List<string>());
                    foreignKeys[name] = fk;
                }

                fk.Cols.Add(reader.GetString(1));
                fk.RefCols.Add(reader.GetString(4));
            }
        }

        return new DiscoveredTable(
            schema,
            table,
            objectType,
            columns,
            primaryKey,
            foreignKeys.Select(kv => new DiscoveredForeignKey(kv.Key, kv.Value.Cols, kv.Value.RefSchema, kv.Value.RefTable, kv.Value.RefCols)).ToList());
    }

    public Exception TranslateException(Exception exception)
    {
        switch (exception)
        {
            case BusinessException:
                return exception;
            case OperationCanceledException:
                return new TargetDatabaseException(SupportalErrorCodes.TargetDatabaseTimeout, "The operation was cancelled or timed out.", exception);
            case SqlException sql:
            {
                var number = sql.Number;
                if (number == -2)
                {
                    return new TargetDatabaseException(SupportalErrorCodes.TargetDatabaseTimeout, "The command timed out.", exception);
                }

                if (ConstraintErrors.Contains(number))
                {
                    var reason = number switch
                    {
                        547 => "a foreign key or check constraint was violated",
                        2601 or 2627 => "a unique key would be duplicated",
                        515 => "a required value is missing",
                        8152 or 2628 => "a value is too long",
                        _ => "a constraint was violated"
                    };
                    return new TargetDatabaseException(SupportalErrorCodes.TargetDatabaseConstraint, reason, exception);
                }

                if (UnavailableErrors.Contains(number))
                {
                    return new TargetDatabaseException(SupportalErrorCodes.TargetDatabaseUnavailable, "The database could not be reached or rejected the connection.", exception);
                }

                // Error numbers are safe to show; messages may contain object names or data, so they are not exposed.
                return new TargetDatabaseException(SupportalErrorCodes.TargetDatabaseError, $"SQL Server error {number}.", exception);
            }
            case DbException:
                return new TargetDatabaseException(SupportalErrorCodes.TargetDatabaseError, "Database error.", exception);
            default:
                return new TargetDatabaseException(SupportalErrorCodes.TargetDatabaseError, "Unexpected database error.", exception);
        }
    }

    public bool IsTransient(Exception exception) =>
        exception is SqlException sql && TransientErrors.Contains(sql.Number);

    public bool IsAuthenticationFailure(Exception exception) =>
        exception is SqlException { Number: 18456 or 18452 };

    public static ColumnDataKind MapKind(string sqlType) => sqlType.ToLowerInvariant() switch
    {
        "char" or "nchar" or "varchar" or "nvarchar" or "text" or "ntext" or "sysname" or "xml" => sqlType is "text" or "ntext" or "xml" ? ColumnDataKind.Other : ColumnDataKind.String,
        "tinyint" or "smallint" => ColumnDataKind.Int16,
        "int" => ColumnDataKind.Int32,
        "bigint" => ColumnDataKind.Int64,
        "decimal" or "numeric" or "money" or "smallmoney" => ColumnDataKind.Decimal,
        "float" or "real" => ColumnDataKind.Double,
        "bit" => ColumnDataKind.Boolean,
        "datetime" or "datetime2" or "smalldatetime" => ColumnDataKind.DateTime,
        "datetimeoffset" => ColumnDataKind.DateTimeOffset,
        "date" => ColumnDataKind.Date,
        "time" => ColumnDataKind.Time,
        "uniqueidentifier" => ColumnDataKind.Guid,
        "binary" or "varbinary" or "image" or "timestamp" or "rowversion" => ColumnDataKind.Binary,
        _ => ColumnDataKind.Other
    };

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        if (value is string s)
        {
            parameter.DbType = DbType.String;
            parameter.Size = Math.Max(128, s.Length);
        }

        command.Parameters.Add(parameter);
    }
}
