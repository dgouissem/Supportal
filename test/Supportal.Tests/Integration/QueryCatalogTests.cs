using Shouldly;
using Supportal.Corrections;
using Supportal.Infrastructure;
using Supportal.Metadata;
using Supportal.Queries;
using Volo.Abp;
using Xunit;

namespace Supportal.Integration;

public class QueryCatalogTests : SupportalTestBase
{
    private IQueryCatalogAppService Catalog => GetRequiredService<IQueryCatalogAppService>();

    [Fact]
    public async Task Approved_read_only_query_runs_with_bound_parameters()
    {
        var result = await AsUserAsync(EngineerId, () => Catalog.ExecuteAsync(CrmContextId, CustomersByStatusQueryId,
            new ExecuteQueryInput { Parameters = new() { ["status"] = "ACTIVE" } }));

        result.Columns.ShouldBe(new[] { "Id", "Name", "Status" });
        result.Rows.Count.ShouldBe(3);
        result.Rows.Select(r => r[1]).ShouldContain("Dan O'Brien");
        result.VersionNumber.ShouldBe(1);

        var history = await AsUserAsync(EngineerId, () => Catalog.GetExecutionsAsync(CrmContextId, new GetQueryExecutionsInput()));
        history.Items.ShouldContain(h => h.Id == result.ExecutionId);
    }

    [Fact]
    public async Task Parameter_values_outside_the_allowed_list_are_rejected()
    {
        var ex = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Catalog.ExecuteAsync(CrmContextId, CustomersByStatusQueryId,
            new ExecuteQueryInput { Parameters = new() { ["status"] = "ACTIVE' OR '1'='1" } })));
        ex.Code.ShouldBe(SupportalErrorCodes.QueryParameterInvalid);

        var unknown = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Catalog.ExecuteAsync(CrmContextId, CustomersByStatusQueryId,
            new ExecuteQueryInput { Parameters = new() { ["status"] = "ACTIVE", ["extra"] = "1" } })));
        unknown.Code.ShouldBe(SupportalErrorCodes.QueryParameterUnknown);

        var missing = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Catalog.ExecuteAsync(CrmContextId, CustomersByStatusQueryId,
            new ExecuteQueryInput())));
        missing.Code.ShouldBe(SupportalErrorCodes.QueryParameterRequired);
    }

    [Fact]
    public async Task Export_produces_csv_when_the_grant_allows_it()
    {
        var stream = await AsUserAsync(EngineerId, () => Catalog.ExportAsync(CrmContextId, CustomersByStatusQueryId,
            new ExecuteQueryInput { Parameters = new() { ["status"] = "PENDING" } }));
        using var reader = new StreamReader(stream.GetStream());
        var csv = await reader.ReadToEndAsync();
        csv.ShouldContain("Id,Name,Status");
        csv.ShouldContain("Eve_Underscore");
    }

    [Fact]
    public async Task Modification_queries_cannot_run_from_the_catalog()
    {
        var ex = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Catalog.ExecuteAsync(BillingContextId, MarkInvoicePaidQueryId,
            new ExecuteQueryInput { Parameters = new() { ["invoiceNo"] = "INV-1" } })));
        ex.Code.ShouldBe(SupportalErrorCodes.QueryModificationRequiresCorrection);
        TargetDatabaseFactory.Scalar(BillingPath, "SELECT COUNT(*) FROM Invoices WHERE Status = 'PAID'").ShouldBe(1L);
    }

    [Fact]
    public async Task Modification_query_runs_through_an_approved_correction_within_the_row_limit()
    {
        var corrections = GetRequiredService<IDataCorrectionAppService>();
        var preview = await AsUserAsync(EngineerId, () => corrections.PrepareQueryExecutionAsync(BillingContextId, new PrepareQueryExecutionInput
        {
            QueryId = MarkInvoicePaidQueryId,
            Parameters = new() { ["invoiceNo"] = "INV-1" },
            IncidentReference = "INC-30",
            Justification = "Paid by wire"
        }));
        preview.RiskLevel.ShouldBe(RiskLevel.High);
        preview.RequiresApproval.ShouldBeTrue();

        await AsUserAsync(EngineerId, () => corrections.SubmitAsync(preview.Request.Id, new SubmitCorrectionInput { Confirmed = true, ConfirmationCode = "BILLING-PROD" }));
        await AsUserAsync(ApproverId, () => GetRequiredService<IApprovalAppService>().ApproveAsync(preview.Request.Id, new ReviewCorrectionInput()));
        var executed = await AsUserAsync(EngineerId, () => corrections.ExecuteAsync(preview.Request.Id,
            new ExecuteCorrectionInput { Confirmed = true, ConfirmationCode = "BILLING-PROD" }));

        executed.Status.ShouldBe(CorrectionStatus.Executed);
        executed.AffectedRows.ShouldBe(2);
        TargetDatabaseFactory.Scalar(BillingPath, "SELECT COUNT(*) FROM Invoices WHERE Status = 'PAID'").ShouldBe(3L);
    }

    [Fact]
    public async Task Too_many_affected_rows_rolls_the_write_back()
    {
        // Lower the context limit to 1 so that INV-1 (two lines) exceeds it.
        await AsUserAsync(AdminId, async () =>
        {
            var contexts = GetRequiredService<DatabaseContexts.IDatabaseContextAppService>();
            var c = await contexts.GetAsync(BillingContextId);
            await contexts.UpdateAsync(BillingContextId, new DatabaseContexts.CreateUpdateDatabaseContextDto
            {
                Code = c.Code, Name = c.Name, ApplicationName = c.ApplicationName, Environment = c.Environment,
                ProviderType = c.ProviderType, ServerIdentifier = c.ServerIdentifier, DatabaseName = c.DatabaseName,
                ReadSecretReference = "config:billing-read", WriteSecretReference = "config:billing-write",
                MaxAffectedRecords = 1
            });
            return true;
        });

        var corrections = GetRequiredService<IDataCorrectionAppService>();
        var preview = await AsUserAsync(EngineerId, () => corrections.PrepareQueryExecutionAsync(BillingContextId, new PrepareQueryExecutionInput
        {
            QueryId = MarkInvoicePaidQueryId,
            Parameters = new() { ["invoiceNo"] = "INV-1" },
            IncidentReference = "INC-31",
            Justification = "Paid by wire"
        }));
        await AsUserAsync(EngineerId, () => corrections.SubmitAsync(preview.Request.Id, new SubmitCorrectionInput { Confirmed = true, ConfirmationCode = "BILLING-PROD" }));
        await AsUserAsync(ApproverId, () => GetRequiredService<IApprovalAppService>().ApproveAsync(preview.Request.Id, new ReviewCorrectionInput()));

        var result = await AsUserAsync(EngineerId, () => corrections.ExecuteAsync(preview.Request.Id,
            new ExecuteCorrectionInput { Confirmed = true, ConfirmationCode = "BILLING-PROD" }));
        result.Status.ShouldBe(CorrectionStatus.Failed);
        result.ExecutionError!.ShouldContain(SupportalErrorCodes.TooManyAffectedRecords);
        TargetDatabaseFactory.Scalar(BillingPath, "SELECT COUNT(*) FROM Invoices WHERE Status = 'PAID'").ShouldBe(1L);
    }

    [Fact]
    public async Task Production_query_versions_need_a_second_person()
    {
        var management = GetRequiredService<IQueryManagementAppService>();
        var created = await AsUserAsync(AdminId, () => management.CreateAsync(BillingContextId, new CreatePredefinedQueryDto
        {
            Code = "open-invoices",
            Name = "Open invoices",
            Kind = QueryKind.ReadOnly,
            InitialVersion = new CreateQueryVersionDto { SqlText = "SELECT InvoiceNo, Line, Amount FROM Invoices WHERE Status = 'OPEN'" }
        }));
        await AsUserAsync(AdminId, () => management.SubmitVersionAsync(BillingContextId, created.Id, 1));

        var self = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(AdminId,
            () => management.ApproveVersionAsync(BillingContextId, created.Id, 1, new ReviewQueryVersionDto())));
        self.Code.ShouldBe(SupportalErrorCodes.QueryCannotApproveOwnVersion);

        // Engineers can't even see the management API.
        await Should.ThrowAsync<Volo.Abp.Authorization.AbpAuthorizationException>(() => AsUserAsync(EngineerId,
            () => management.ApproveVersionAsync(BillingContextId, created.Id, 1, new ReviewQueryVersionDto())));

        await AsUserAsync(ApproverId, () => management.ApproveVersionAsync(BillingContextId, created.Id, 1, new ReviewQueryVersionDto()));
    }

    [Fact]
    public async Task Unsafe_sql_is_rejected_when_a_version_is_created()
    {
        var management = GetRequiredService<IQueryManagementAppService>();
        var ex = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(AdminId, () => management.CreateAsync(CrmContextId, new CreatePredefinedQueryDto
        {
            Code = "sneaky",
            Name = "Sneaky",
            Kind = QueryKind.ReadOnly,
            InitialVersion = new CreateQueryVersionDto { SqlText = "SELECT * FROM Customers; DROP TABLE Customers" }
        })));
        ex.Code.ShouldBe(SupportalErrorCodes.QuerySqlRejected);
    }

    [Fact]
    public async Task Production_adapter_must_be_certified()
    {
        // The real SQLite adapter is never production-ready; resolving a production context through it fails.
        var real = new TargetDatabases.Providers.Sqlite.SqliteDatabaseProvider();
        real.IsProductionReady.ShouldBeFalse();
        await Task.CompletedTask;
    }
}
