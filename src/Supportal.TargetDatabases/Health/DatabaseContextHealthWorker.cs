using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Supportal.DatabaseContexts;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Threading;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace Supportal.TargetDatabases.Health;

/// <summary>Periodically tests every active context with its read credential and records availability.</summary>
public class DatabaseContextHealthWorker : AsyncPeriodicBackgroundWorkerBase
{
    public DatabaseContextHealthWorker(AbpAsyncTimer timer, IServiceScopeFactory serviceScopeFactory, IOptions<SupportalTargetDatabaseOptions> options)
        : base(timer, serviceScopeFactory)
    {
        var interval = options.Value.HealthCheckInterval;
        Timer.Period = interval > TimeSpan.Zero ? (int)interval.TotalMilliseconds : int.MaxValue;
    }

    protected override async Task DoWorkAsync(PeriodicBackgroundWorkerContext workerContext)
    {
        var services = workerContext.ServiceProvider;
        var repository = services.GetRequiredService<IRepository<DatabaseContext, Guid>>();
        var resolver = services.GetRequiredService<DatabaseContextResolver>();
        var executor = services.GetRequiredService<IDatabaseQueryExecutor>();
        var clock = services.GetRequiredService<IClock>();
        var uowManager = services.GetRequiredService<IUnitOfWorkManager>();

        List<Guid> ids;
        using (var uow = uowManager.Begin(requiresNew: true))
        {
            ids = (await repository.GetListAsync(c => c.Status == DatabaseContextStatus.Active)).Select(c => c.Id).ToList();
            await uow.CompleteAsync();
        }

        foreach (var id in ids)
        {
            using var uow = uowManager.Begin(requiresNew: true);
            var context = await repository.GetAsync(id);
            try
            {
                var resolved = await resolver.ResolveForConnectionTestAsync(id);
                var result = await executor.TestConnectionAsync(resolved);
                context.RecordHealth(result.Success ? DatabaseAvailabilityStatus.Available : DatabaseAvailabilityStatus.Unavailable, result.Message, clock.Now);
            }
            catch (Exception ex)
            {
                Logger.LogWarning("Health check failed for context {ContextCode}: {Message}", context.Code, ex.Message);
                context.RecordHealth(DatabaseAvailabilityStatus.Unavailable, "Health check failed.", clock.Now);
            }

            await repository.UpdateAsync(context);
            await uow.CompleteAsync();
        }
    }
}
