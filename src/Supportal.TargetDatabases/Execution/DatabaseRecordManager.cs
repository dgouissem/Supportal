using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Text;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace Supportal.TargetDatabases.Execution;

/// <summary>
/// Generic, metadata-driven record access. Every identifier comes from a <see cref="TableDescriptor"/>
/// (the admin-approved allowlist) and is quoted by the provider dialect; every value is a parameter.
/// </summary>
public class DatabaseRecordManager : IDatabaseRecordManager, ITransientDependency
{
    private readonly IDatabaseConnectionFactory _connectionFactory;
    private readonly IDatabaseProviderRegistry _providerRegistry;

    public DatabaseRecordManager(IDatabaseConnectionFactory connectionFactory, IDatabaseProviderRegistry providerRegistry)
    {
        _connectionFactory = connectionFactory;
        _providerRegistry = providerRegistry;
    }

    public virtual async Task<TabularResult> QueryAsync(ResolvedDatabaseContext context, TableDescriptor table, RecordQuery query, CancellationToken cancellationToken = default)
    {
        var provider = _providerRegistry.Get(context.ProviderType);
        var dialect = provider.Dialect;
        var stopwatch = Stopwatch.StartNew();

        var selectColumns = (query.SelectColumns.Count > 0 ? query.SelectColumns.Select(table.GetColumn) : table.Columns).ToList();
        var take = Math.Clamp(query.Take, 1, context.MaxResultRows);
        var skip = Math.Max(0, query.Skip);

        try
        {
            await using var connection = await _connectionFactory.OpenAsync(context, cancellationToken);
            await using var transaction = await connection.Connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            try
            {
                await provider.PrepareReadOnlyAsync(connection.Connection, transaction, cancellationToken);

                long? total = null;
                if (query.IncludeTotalCount)
                {
                    await using var countCommand = NewCommand(connection.Connection, transaction, context);
                    var countWhere = BuildWhere(countCommand, dialect, table, query);
                    countCommand.CommandText = $"SELECT COUNT(*) FROM {dialect.QualifiedTableName(table.SchemaName, table.TableName)}{countWhere}";
                    total = Convert.ToInt64(await countCommand.ExecuteScalarAsync(cancellationToken));
                }

                await using var command = NewCommand(connection.Connection, transaction, context);
                var where = BuildWhere(command, dialect, table, query);
                var orderBy = BuildOrderBy(dialect, table, query);
                var sql = $"SELECT {string.Join(", ", selectColumns.Select(c => dialect.QuoteIdentifier(c.Name)))} " +
                          $"FROM {dialect.QualifiedTableName(table.SchemaName, table.TableName)}{where} ORDER BY {orderBy}";
                command.CommandText = dialect.ApplyPaging(sql, dialect.ParameterPrefix + "__skip", dialect.ParameterPrefix + "__take");
                command.AddValue(dialect.ParameterPrefix + "__skip", skip);
                command.AddValue(dialect.ParameterPrefix + "__take", take);

                var rows = new List<object?[]>();
                await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
                {
                    while (await reader.ReadAsync(cancellationToken))
                    {
                        var values = new object?[selectColumns.Count];
                        for (var i = 0; i < values.Length; i++)
                        {
                            values[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                        }

                        rows.Add(values);
                    }
                }

                return new TabularResult
                {
                    Columns = selectColumns.Select(c => c.Name).ToList(),
                    Rows = rows,
                    TotalCount = total,
                    Truncated = total.HasValue && skip + rows.Count < total,
                    ElapsedMilliseconds = stopwatch.ElapsedMilliseconds
                };
            }
            finally
            {
                await DatabaseQueryExecutor.SafeRollbackAsync(transaction);
            }
        }
        catch (Exception ex) when (ex is not BusinessException)
        {
            throw provider.TranslateException(ex);
        }
    }

    public virtual async Task<IReadOnlyDictionary<string, object?>?> GetAsync(ResolvedDatabaseContext context, TableDescriptor table, RecordKey key, CancellationToken cancellationToken = default)
    {
        var provider = _providerRegistry.Get(context.ProviderType);
        var dialect = provider.Dialect;
        try
        {
            await using var connection = await _connectionFactory.OpenAsync(context, cancellationToken);
            await using var transaction = await connection.Connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            try
            {
                if (context.Intent == DatabaseAccessIntent.Read)
                {
                    await provider.PrepareReadOnlyAsync(connection.Connection, transaction, cancellationToken);
                }

                await using var command = NewCommand(connection.Connection, transaction, context);
                var keyWhere = BuildKeyWhere(command, dialect, table, key);
                // Fetch at most two rows so a non-unique "key" is detected instead of silently picking one.
                var sql = $"SELECT {string.Join(", ", table.Columns.Select(c => dialect.QuoteIdentifier(c.Name)))} " +
                          $"FROM {dialect.QualifiedTableName(table.SchemaName, table.TableName)} WHERE {keyWhere}";
                command.CommandText = sql;

                Dictionary<string, object?>? result = null;
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    if (result != null)
                    {
                        throw new BusinessException(SupportalErrorCodes.InvalidRecordKey);
                    }

                    result = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                    for (var i = 0; i < table.Columns.Count; i++)
                    {
                        result[table.Columns[i].Name] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                    }
                }

                return result;
            }
            finally
            {
                await DatabaseQueryExecutor.SafeRollbackAsync(transaction);
            }
        }
        catch (Exception ex) when (ex is not BusinessException)
        {
            throw provider.TranslateException(ex);
        }
    }

    public virtual async Task<int> InsertAsync(ResolvedDatabaseContext context, TableDescriptor table, IReadOnlyDictionary<string, object?> values, CancellationToken cancellationToken = default)
    {
        EnsureWrite(context);
        if (values.Count == 0)
        {
            throw new BusinessException(SupportalErrorCodes.CorrectionNoChanges);
        }

        return await ExecuteWriteAsync(context, 1, (command, dialect) =>
        {
            var columns = new List<string>();
            var parameters = new List<string>();
            var i = 0;
            foreach (var (name, value) in values)
            {
                var column = table.GetColumn(name);
                if (column.IsIdentity)
                {
                    throw new BusinessException(SupportalErrorCodes.ColumnNotEditable).WithData("column", column.Name);
                }

                var parameter = dialect.ParameterPrefix + "v" + i++;
                columns.Add(dialect.QuoteIdentifier(column.Name));
                parameters.Add(parameter);
                command.AddValue(parameter, value);
            }

            command.CommandText = $"INSERT INTO {dialect.QualifiedTableName(table.SchemaName, table.TableName)} " +
                                  $"({string.Join(", ", columns)}) VALUES ({string.Join(", ", parameters)})";
        }, cancellationToken);
    }

    public virtual async Task<int> UpdateAsync(
        ResolvedDatabaseContext context,
        TableDescriptor table,
        RecordKey key,
        IReadOnlyDictionary<string, object?> newValues,
        IReadOnlyDictionary<string, object?> expectedValues,
        int maxAffectedRows,
        CancellationToken cancellationToken = default)
    {
        EnsureWrite(context);
        if (newValues.Count == 0)
        {
            throw new BusinessException(SupportalErrorCodes.CorrectionNoChanges);
        }

        return await ExecuteWriteAsync(context, maxAffectedRows, (command, dialect) =>
        {
            var assignments = new List<string>();
            var i = 0;
            foreach (var (name, value) in newValues)
            {
                var column = table.GetColumn(name);
                if (column.IsPrimaryKey || column.IsIdentity)
                {
                    throw new BusinessException(SupportalErrorCodes.ColumnNotEditable).WithData("column", column.Name);
                }

                var parameter = dialect.ParameterPrefix + "s" + i++;
                assignments.Add($"{dialect.QuoteIdentifier(column.Name)} = {parameter}");
                command.AddValue(parameter, value);
            }

            var where = BuildKeyWhere(command, dialect, table, key) + BuildExpectedWhere(command, dialect, table, expectedValues);
            command.CommandText = $"UPDATE {dialect.QualifiedTableName(table.SchemaName, table.TableName)} SET {string.Join(", ", assignments)} WHERE {where}";
        }, cancellationToken);
    }

    public virtual async Task<int> DeleteAsync(
        ResolvedDatabaseContext context,
        TableDescriptor table,
        RecordKey key,
        IReadOnlyDictionary<string, object?> expectedValues,
        int maxAffectedRows,
        CancellationToken cancellationToken = default)
    {
        EnsureWrite(context);
        return await ExecuteWriteAsync(context, maxAffectedRows, (command, dialect) =>
        {
            var where = BuildKeyWhere(command, dialect, table, key) + BuildExpectedWhere(command, dialect, table, expectedValues);
            command.CommandText = $"DELETE FROM {dialect.QualifiedTableName(table.SchemaName, table.TableName)} WHERE {where}";
        }, cancellationToken);
    }

    private async Task<int> ExecuteWriteAsync(
        ResolvedDatabaseContext context,
        int maxAffectedRows,
        Action<DbCommand, ISqlDialect> build,
        CancellationToken cancellationToken)
    {
        var provider = _providerRegistry.Get(context.ProviderType);
        try
        {
            await using var connection = await _connectionFactory.OpenAsync(context, cancellationToken);
            await using var transaction = await connection.Connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
            try
            {
                await using var command = NewCommand(connection.Connection, transaction, context);
                build(command, provider.Dialect);
                var affected = await command.ExecuteNonQueryAsync(cancellationToken);
                if (affected > maxAffectedRows)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    throw new BusinessException(SupportalErrorCodes.TooManyAffectedRecords)
                        .WithData("affected", affected)
                        .WithData("max", maxAffectedRows);
                }

                await transaction.CommitAsync(CancellationToken.None);
                return affected;
            }
            catch
            {
                await DatabaseQueryExecutor.SafeRollbackAsync(transaction);
                throw;
            }
        }
        catch (Exception ex) when (ex is not BusinessException)
        {
            throw provider.TranslateException(ex);
        }
    }

    private static DbCommand NewCommand(DbConnection connection, DbTransaction transaction, ResolvedDatabaseContext context)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandTimeout = context.CommandTimeoutSeconds;
        return command;
    }

    private static string BuildKeyWhere(DbCommand command, ISqlDialect dialect, TableDescriptor table, RecordKey key)
    {
        if (table.PrimaryKey.Count == 0)
        {
            throw new BusinessException(SupportalErrorCodes.PrimaryKeyRequired).WithData("table", $"{table.SchemaName}.{table.TableName}");
        }

        if (key.Values.Count != table.PrimaryKey.Count)
        {
            throw new BusinessException(SupportalErrorCodes.InvalidRecordKey);
        }

        var parts = new List<string>();
        var i = 0;
        foreach (var column in table.PrimaryKey)
        {
            var match = key.Values.FirstOrDefault(kv => string.Equals(kv.Key, column.Name, StringComparison.OrdinalIgnoreCase));
            if (match.Key == null || match.Value == null)
            {
                throw new BusinessException(SupportalErrorCodes.InvalidRecordKey);
            }

            var parameter = dialect.ParameterPrefix + "k" + i++;
            parts.Add($"{dialect.QuoteIdentifier(column.Name)} = {parameter}");
            command.AddValue(parameter, match.Value);
        }

        return string.Join(" AND ", parts);
    }

    private static string BuildExpectedWhere(DbCommand command, ISqlDialect dialect, TableDescriptor table, IReadOnlyDictionary<string, object?> expected)
    {
        var sb = new StringBuilder();
        var i = 0;
        foreach (var (name, value) in expected)
        {
            var column = table.GetColumn(name);
            if (value == null)
            {
                sb.Append($" AND {dialect.QuoteIdentifier(column.Name)} IS NULL");
                continue;
            }

            var parameter = dialect.ParameterPrefix + "e" + i++;
            sb.Append($" AND {dialect.QuoteIdentifier(column.Name)} = {parameter}");
            command.AddValue(parameter, value);
        }

        return sb.ToString();
    }

    private static string BuildWhere(DbCommand command, ISqlDialect dialect, TableDescriptor table, RecordQuery query)
    {
        var parts = new List<string>();
        var i = 0;
        foreach (var filter in query.Filters)
        {
            var column = table.GetColumn(filter.Column);
            var quoted = dialect.QuoteIdentifier(column.Name);
            if (filter.Operator == FilterOperator.IsNull)
            {
                parts.Add($"{quoted} IS NULL");
                continue;
            }

            if (filter.Operator == FilterOperator.IsNotNull)
            {
                parts.Add($"{quoted} IS NOT NULL");
                continue;
            }

            if (filter.Value == null)
            {
                throw new BusinessException(SupportalErrorCodes.ValueValidationFailed).WithData("column", column.Name);
            }

            var parameter = dialect.ParameterPrefix + "f" + i++;
            switch (filter.Operator)
            {
                case FilterOperator.Contains:
                case FilterOperator.StartsWith:
                    var text = EscapeLike(Convert.ToString(filter.Value, System.Globalization.CultureInfo.InvariantCulture) ?? "", dialect.LikeEscapeCharacter);
                    command.AddValue(parameter, filter.Operator == FilterOperator.Contains ? $"%{text}%" : $"{text}%");
                    parts.Add($"{quoted} LIKE {parameter} ESCAPE '{dialect.LikeEscapeCharacter}'");
                    break;
                default:
                    var op = filter.Operator switch
                    {
                        FilterOperator.Equals => "=",
                        FilterOperator.NotEquals => "<>",
                        FilterOperator.GreaterThan => ">",
                        FilterOperator.GreaterThanOrEqual => ">=",
                        FilterOperator.LessThan => "<",
                        FilterOperator.LessThanOrEqual => "<=",
                        _ => throw new BusinessException(SupportalErrorCodes.ValueValidationFailed).WithData("column", column.Name)
                    };
                    command.AddValue(parameter, filter.Value);
                    parts.Add($"{quoted} {op} {parameter}");
                    break;
            }
        }

        if (!string.IsNullOrWhiteSpace(query.SearchText) && query.SearchColumns.Count > 0)
        {
            var parameter = dialect.ParameterPrefix + "q";
            command.AddValue(parameter, "%" + EscapeLike(query.SearchText.Trim(), dialect.LikeEscapeCharacter) + "%");
            var ors = query.SearchColumns
                .Select(table.GetColumn)
                .Select(c => $"{dialect.QuoteIdentifier(c.Name)} LIKE {parameter} ESCAPE '{dialect.LikeEscapeCharacter}'");
            parts.Add("(" + string.Join(" OR ", ors) + ")");
        }

        return parts.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", parts);
    }

    private static string BuildOrderBy(ISqlDialect dialect, TableDescriptor table, RecordQuery query)
    {
        var direction = query.SortDescending ? " DESC" : " ASC";
        if (!string.IsNullOrWhiteSpace(query.SortColumn))
        {
            var column = table.GetColumn(query.SortColumn);
            var tieBreakers = table.PrimaryKey.Where(k => k.Name != column.Name).Select(k => dialect.QuoteIdentifier(k.Name));
            return string.Join(", ", new[] { dialect.QuoteIdentifier(column.Name) + direction }.Concat(tieBreakers));
        }

        if (table.DefaultSortColumn != null)
        {
            return dialect.QuoteIdentifier(table.GetColumn(table.DefaultSortColumn).Name) + direction;
        }

        if (table.PrimaryKey.Count > 0)
        {
            return string.Join(", ", table.PrimaryKey.Select(k => dialect.QuoteIdentifier(k.Name) + direction));
        }

        return dialect.QuoteIdentifier(table.Columns[0].Name) + direction;
    }

    private static string EscapeLike(string value, char escape) =>
        value.Replace(escape.ToString(), escape + escape.ToString())
            .Replace("%", escape + "%")
            .Replace("_", escape + "_")
            .Replace("[", escape + "[");

    private static void EnsureWrite(ResolvedDatabaseContext context)
    {
        if (context.Intent != DatabaseAccessIntent.Write)
        {
            throw new InvalidOperationException($"Context {context.Code} was resolved for reads; writes need a write resolution.");
        }
    }
}
