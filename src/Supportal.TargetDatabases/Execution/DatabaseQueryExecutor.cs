using System.Data;
using System.Data.Common;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Supportal.DatabaseContexts;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace Supportal.TargetDatabases.Execution;

/// <summary>Executes approved query definitions. There is no entry point for arbitrary SQL from users.</summary>
public class DatabaseQueryExecutor : IDatabaseQueryExecutor, ITransientDependency
{
    private readonly IDatabaseConnectionFactory _connectionFactory;
    private readonly IDatabaseProviderRegistry _providerRegistry;
    private readonly SupportalTargetDatabaseOptions _options;

    public ILogger<DatabaseQueryExecutor> Logger { get; set; } = NullLogger<DatabaseQueryExecutor>.Instance;

    public DatabaseQueryExecutor(
        IDatabaseConnectionFactory connectionFactory,
        IDatabaseProviderRegistry providerRegistry,
        IOptions<SupportalTargetDatabaseOptions> options)
    {
        _connectionFactory = connectionFactory;
        _providerRegistry = providerRegistry;
        _options = options.Value;
    }

    public virtual async Task<ConnectionTestResult> TestConnectionAsync(ResolvedDatabaseContext context, CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            await using var connection = await _connectionFactory.OpenAsync(context, cancellationToken);
            var version = await connection.Provider.GetServerVersionAsync(connection.Connection, cancellationToken);
            // A trivial read. Connection tests never modify anything.
            await using var command = connection.Connection.CreateCommand();
            command.CommandText = "SELECT 1";
            command.CommandTimeout = context.ConnectionTimeoutSeconds;
            await command.ExecuteScalarAsync(cancellationToken);
            return new ConnectionTestResult(true, stopwatch.ElapsedMilliseconds, "Connection succeeded.", version);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Connection test failed for context {ContextCode}.", context.Code);
            var message = ex is BusinessException be && be.Data["reason"] is string reason ? reason : "Connection failed.";
            return new ConnectionTestResult(false, stopwatch.ElapsedMilliseconds, message, null);
        }
    }

    public virtual async Task<TabularResult> ExecuteReadAsync(ResolvedDatabaseContext context, QueryCommand command, int maxRows, CancellationToken cancellationToken = default)
    {
        EnsureIntent(context, DatabaseAccessIntent.Read);
        var provider = _providerRegistry.Get(context.ProviderType);
        EnsureDefinitionSupported(provider, command);

        var attempts = 0;
        while (true)
        {
            try
            {
                return await ExecuteReadOnceAsync(context, provider, command, maxRows, cancellationToken);
            }
            catch (Exception ex) when (attempts < _options.ReadRetryCount && provider.IsTransient(ex) && !cancellationToken.IsCancellationRequested)
            {
                // Reads are idempotent (and rolled back), so a single retry on a transient error is safe.
                attempts++;
                Logger.LogWarning("Transient error on read for context {ContextCode}; retrying ({Attempt}).", context.Code, attempts);
                await Task.Delay(TimeSpan.FromMilliseconds(250 * attempts), cancellationToken);
            }
            catch (Exception ex) when (ex is not BusinessException)
            {
                throw provider.TranslateException(ex);
            }
        }
    }

    private async Task<TabularResult> ExecuteReadOnceAsync(
        ResolvedDatabaseContext context,
        IDatabaseProvider provider,
        QueryCommand command,
        int maxRows,
        CancellationToken cancellationToken)
    {
        var timeout = Math.Max(1, Math.Min(command.TimeoutSeconds, context.MaxQueryExecutionSeconds));
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(timeout + 1));

        var stopwatch = Stopwatch.StartNew();
        await using var connection = await _connectionFactory.OpenAsync(context, cts.Token);
        await using var transaction = await connection.Connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cts.Token);
        try
        {
            await provider.PrepareReadOnlyAsync(connection.Connection, transaction, cts.Token);
            await using var dbCommand = CreateCommand(connection.Connection, transaction, provider, command, timeout);
            await using var reader = await dbCommand.ExecuteReaderAsync(CommandBehavior.SingleResult, cts.Token);

            var columns = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToList();
            var rows = new List<object?[]>();
            var truncated = false;
            while (await reader.ReadAsync(cts.Token))
            {
                if (rows.Count >= maxRows)
                {
                    truncated = true;
                    break;
                }

                var values = new object?[reader.FieldCount];
                for (var i = 0; i < values.Length; i++)
                {
                    values[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                }

                rows.Add(values);
            }

            return new TabularResult
            {
                Columns = columns,
                Rows = rows,
                Truncated = truncated,
                ElapsedMilliseconds = stopwatch.ElapsedMilliseconds
            };
        }
        finally
        {
            // Read-only queries never commit anything.
            await SafeRollbackAsync(transaction);
        }
    }

    public virtual async Task<int> ExecuteModificationAsync(ResolvedDatabaseContext context, QueryCommand command, int maxAffectedRows, CancellationToken cancellationToken = default)
    {
        EnsureIntent(context, DatabaseAccessIntent.Write);
        var provider = _providerRegistry.Get(context.ProviderType);
        EnsureDefinitionSupported(provider, command);
        var timeout = Math.Max(1, Math.Min(command.TimeoutSeconds, context.MaxQueryExecutionSeconds));

        await using var connection = await _connectionFactory.OpenAsync(context, cancellationToken);
        await using var transaction = await connection.Connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await using var dbCommand = CreateCommand(connection.Connection, transaction, provider, command, timeout);
            var affected = await dbCommand.ExecuteNonQueryAsync(cancellationToken);
            if (affected > maxAffectedRows)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                throw new BusinessException(SupportalErrorCodes.TooManyAffectedRecords)
                    .WithData("affected", affected)
                    .WithData("max", maxAffectedRows);
            }

            await transaction.CommitAsync(CancellationToken.None);
            return Math.Max(affected, 0);
        }
        catch (Exception ex) when (ex is not BusinessException)
        {
            await SafeRollbackAsync(transaction);
            // Never retried: modifications are not assumed to be idempotent.
            throw provider.TranslateException(ex);
        }
    }

    private static DbCommand CreateCommand(DbConnection connection, DbTransaction transaction, IDatabaseProvider provider, QueryCommand command, int timeoutSeconds)
    {
        var dbCommand = connection.CreateCommand();
        dbCommand.Transaction = transaction;
        dbCommand.CommandTimeout = timeoutSeconds;
        if (command.StoredProcedureName != null)
        {
            dbCommand.CommandType = CommandType.StoredProcedure;
            dbCommand.CommandText = command.StoredProcedureName;
        }
        else
        {
            dbCommand.CommandType = CommandType.Text;
            dbCommand.CommandText = command.SqlText ?? throw new BusinessException(SupportalErrorCodes.QuerySqlRejected).WithData("reason", "empty");
        }

        foreach (var (name, value) in command.Parameters)
        {
            dbCommand.AddValue(provider.Dialect.ParameterPrefix + name, value);
        }

        return dbCommand;
    }

    private static void EnsureDefinitionSupported(IDatabaseProvider provider, QueryCommand command)
    {
        if (command.StoredProcedureName != null && !provider.SupportsStoredProcedures)
        {
            throw new BusinessException(SupportalErrorCodes.ProviderNotImplemented).WithData("provider", provider.ProviderType);
        }
    }

    private static void EnsureIntent(ResolvedDatabaseContext context, DatabaseAccessIntent intent)
    {
        if (context.Intent != intent)
        {
            throw new InvalidOperationException($"Context {context.Code} was resolved for {context.Intent}, but {intent} is required.");
        }
    }

    internal static async Task SafeRollbackAsync(DbTransaction transaction)
    {
        try
        {
            if (transaction.Connection != null)
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }
        }
        catch (InvalidOperationException)
        {
            // Already completed.
        }
        catch (DbException)
        {
            // Connection broken; the server rolls back on its own.
        }
    }
}
