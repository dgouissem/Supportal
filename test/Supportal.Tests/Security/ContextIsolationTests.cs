using Shouldly;
using Supportal.Auditing;
using Supportal.Corrections;
using Supportal.DataExplorer;
using Supportal.DatabaseContexts;
using Supportal.Infrastructure;
using Supportal.Queries;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Repositories;
using Xunit;

namespace Supportal.Security;

/// <summary>Cross-context access, id manipulation (IDOR), privilege checks and connection-secret exposure.</summary>
public class ContextIsolationTests : SupportalTestBase
{
    private IDataExplorerAppService Explorer => GetRequiredService<IDataExplorerAppService>();

    [Fact]
    public async Task Access_to_one_context_does_not_imply_access_to_another()
    {
        var available = await AsUserAsync(OutsiderId, () => GetRequiredService<IContextSelectionAppService>().GetAvailableAsync());
        available.Items.Select(c => c.Code).ShouldBe(new[] { "BILLING-PROD" });

        var ex = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(OutsiderId, () => GetRequiredService<IContextSelectionAppService>().SelectAsync(CrmContextId)));
        ex.Code.ShouldBe(SupportalErrorCodes.ContextAccessDenied);

        await Should.ThrowAsync<BusinessException>(() => AsUserAsync(OutsiderId, () => Explorer.GetRecordsAsync(CrmContextId, CustomersTableId, new GetRecordsInput())));

        var denied = await WithUnitOfWorkAsync(() => GetRequiredService<IRepository<DatabaseAccessAuditLog, Guid>>().GetListAsync(l => l.AccessType == DataAccessType.AccessDenied));
        denied.ShouldContain(l => l.UserId == OutsiderId && l.DatabaseContextId == CrmContextId);
    }

    [Fact]
    public async Task Unknown_context_ids_are_indistinguishable_from_forbidden_ones()
    {
        var ex = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Explorer.GetNavigationAsync(Guid.NewGuid())));
        ex.Code.ShouldBe(SupportalErrorCodes.ContextAccessDenied);
    }

    [Fact]
    public async Task Table_ids_cannot_be_used_across_contexts()
    {
        // The engineer may use both contexts, but a CRM table id with the Billing context id must not resolve.
        var ex = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Explorer.GetRecordsAsync(BillingContextId, CustomersTableId, new GetRecordsInput())));
        ex.Code.ShouldBe(SupportalErrorCodes.TableNotAuthorized);
    }

    [Fact]
    public async Task Queries_cannot_be_executed_against_another_context()
    {
        var catalog = GetRequiredService<IQueryCatalogAppService>();
        var ex = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => catalog.ExecuteAsync(BillingContextId, CustomersByStatusQueryId,
            new ExecuteQueryInput { Parameters = new() { ["status"] = "ACTIVE" } })));
        ex.Code.ShouldBe(SupportalErrorCodes.QueryNotFound);
    }

    [Fact]
    public async Task Read_only_grants_cannot_write()
    {
        var corrections = GetRequiredService<IDataCorrectionAppService>();
        var ex = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(OutsiderId, () => corrections.PrepareRecordChangeAsync(BillingContextId, new PrepareRecordChangeInput
        {
            TableId = InvoicesTableId,
            Operation = CorrectionOperationType.Update,
            Key = new() { ["InvoiceNo"] = "INV-1", ["Line"] = "1" },
            Values = new() { ["Status"] = "PAID" },
            IncidentReference = "INC-100",
            Justification = "test"
        })));
        ex.Code.ShouldBe(SupportalErrorCodes.ContextAccessDenied);
    }

    [Fact]
    public async Task Engineers_cannot_manage_contexts_or_grant_themselves_access()
    {
        var contexts = GetRequiredService<IDatabaseContextAppService>();
        await Should.ThrowAsync<AbpAuthorizationException>(() => AsUserAsync(OutsiderId, () => contexts.SetPermissionAsync(CrmContextId, new SetDatabaseContextPermissionDto
        {
            ProviderName = PermissionGrantProviderNames.User,
            ProviderKey = OutsiderId.ToString(),
            AllowedOperations = Metadata.TableOperations.All
        })));
        await Should.ThrowAsync<AbpAuthorizationException>(() => AsUserAsync(EngineerId, () => contexts.UpdateAsync(CrmContextId, new CreateUpdateDatabaseContextDto
        {
            Code = "CRM-DEV", Name = "CRM", ApplicationName = "CRM", ServerIdentifier = "local", DatabaseName = "crm"
        })));
        await Should.ThrowAsync<AbpAuthorizationException>(() => AsUserAsync(EngineerId, () => GetRequiredService<ISupportalAuditLogAppService>().GetModificationLogsAsync(new GetAuditLogsInput())));
    }

    [Fact]
    public async Task Connection_secrets_are_never_exposed()
    {
        var dto = await AsUserAsync(AdminId, () => GetRequiredService<IDatabaseContextAppService>().GetAsync(CrmContextId));
        dto.ReadSecretReference.ShouldBe("config:crm-read");
        System.Text.Json.JsonSerializer.Serialize(dto).ShouldNotContain(CrmPath);

        var selectable = await AsUserAsync(EngineerId, () => GetRequiredService<IContextSelectionAppService>().GetAvailableAsync());
        System.Text.Json.JsonSerializer.Serialize(selectable).ShouldNotContain("config:");

        var history = await AsUserAsync(AdminId, () => GetRequiredService<IDatabaseContextAppService>().GetHistoryAsync(CrmContextId));
        history.Items.ShouldAllBe(h => !h.SnapshotJson.Contains(CrmPath));
    }

    [Fact]
    public async Task Admins_cannot_store_raw_connection_strings()
    {
        var contexts = GetRequiredService<IDatabaseContextAppService>();
        var ex = await Should.ThrowAsync<Exception>(() => AsUserAsync(AdminId, () => contexts.CreateAsync(new CreateUpdateDatabaseContextDto
        {
            Code = "EVIL",
            Name = "Evil",
            ApplicationName = "Evil",
            ServerIdentifier = "x",
            DatabaseName = "x",
            ReadSecretReference = "Server=attacker;Database=x;User Id=sa;Password=p"
        })));
        ex.ShouldBeAssignableTo<Volo.Abp.Validation.AbpValidationException>();
    }

    [Fact]
    public async Task Sensitive_values_are_visible_only_with_both_grants()
    {
        // The approver's grant lacks CanViewSensitiveData; even an admin needs a context grant to browse data.
        var page = await AsUserAsync(ApproverId, () => Explorer.GetRecordsAsync(CrmContextId, CustomersTableId, new GetRecordsInput()));
        page.Rows.ShouldAllBe(r => r["Ssn"] == null || r["Ssn"] == SensitiveValueMasker.Mask);

        var ex = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(AdminId, () => Explorer.GetNavigationAsync(CrmContextId)));
        ex.Code.ShouldBe(SupportalErrorCodes.ContextAccessDenied);
    }
}
