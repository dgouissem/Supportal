using Shouldly;
using Supportal.Auditing;
using Supportal.DataExplorer;
using Supportal.DatabaseContexts;
using Supportal.Infrastructure;
using Supportal.Metadata;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Xunit;

namespace Supportal.Integration;

public class DataExplorerTests : SupportalTestBase
{
    private IDataExplorerAppService Explorer => GetRequiredService<IDataExplorerAppService>();

    [Fact]
    public async Task Navigation_follows_the_selected_context()
    {
        var crm = await AsUserAsync(EngineerId, () => Explorer.GetNavigationAsync(CrmContextId));
        var billing = await AsUserAsync(EngineerId, () => Explorer.GetNavigationAsync(BillingContextId));

        crm.Items.SelectMany(s => s.Tables).Select(t => t.TableName).ShouldBe(new[] { "Customers" });
        billing.Items.SelectMany(s => s.Tables).Select(t => t.TableName).ShouldBe(new[] { "Invoices" });
    }

    [Fact]
    public async Task Browsing_returns_only_authorized_columns_and_masks_sensitive_values()
    {
        var page = await AsUserAsync(EngineerId, () => Explorer.GetRecordsAsync(CrmContextId, CustomersTableId, new GetRecordsInput { MaxResultCount = 10 }));

        page.TotalCount.ShouldBe(5);
        page.Columns.ShouldNotContain("InternalNotes");
        page.Rows[0]["Ssn"].ShouldBe(SensitiveValueMasker.Mask);
        page.Rows[0]["Name"].ShouldBe("Alice Martin");
    }

    [Fact]
    public async Task Search_filter_sort_and_paging()
    {
        var search = await AsUserAsync(EngineerId, () => Explorer.GetRecordsAsync(CrmContextId, CustomersTableId,
            new GetRecordsInput { Search = "100%", MaxResultCount = 10 }));
        search.Rows.Select(r => r["Name"]).ShouldBe(new[] { "Carol 100% Real" });

        var underscore = await AsUserAsync(EngineerId, () => Explorer.GetRecordsAsync(CrmContextId, CustomersTableId,
            new GetRecordsInput { Search = "_", MaxResultCount = 10 }));
        underscore.Rows.Select(r => r["Name"]).ShouldBe(new[] { "Eve_Underscore" });

        var filtered = await AsUserAsync(EngineerId, () => Explorer.GetRecordsAsync(CrmContextId, CustomersTableId, new GetRecordsInput
        {
            Filters = new() { new RecordFilterDto { Column = "Status", Operator = FilterOperator.Equals, Value = "ACTIVE" } },
            SortColumn = "Name",
            SortDescending = true,
            SkipCount = 1,
            MaxResultCount = 1
        }));
        filtered.TotalCount.ShouldBe(3);
        filtered.Rows.Single()["Name"].ShouldBe("Carol 100% Real");
    }

    [Fact]
    public async Task Injection_attempts_are_treated_as_data()
    {
        var page = await AsUserAsync(EngineerId, () => Explorer.GetRecordsAsync(CrmContextId, CustomersTableId, new GetRecordsInput
        {
            Search = "x' OR '1'='1'; DROP TABLE Customers; --",
            Filters = new() { new RecordFilterDto { Column = "Name", Operator = FilterOperator.Contains, Value = "' OR 1=1 --" } }
        }));
        page.Rows.ShouldBeEmpty();
        TargetDatabaseFactory.Scalar(CrmPath, "SELECT COUNT(*) FROM Customers").ShouldBe(5L);

        await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Explorer.GetRecordsAsync(CrmContextId, CustomersTableId,
            new GetRecordsInput { SortColumn = "Name; DROP TABLE Customers" })));
    }

    [Fact]
    public async Task Hidden_columns_cannot_be_filtered_or_sorted()
    {
        var ex = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Explorer.GetRecordsAsync(CrmContextId, CustomersTableId,
            new GetRecordsInput { Filters = new() { new RecordFilterDto { Column = "InternalNotes", Operator = FilterOperator.IsNotNull } } })));
        ex.Code.ShouldBe(SupportalErrorCodes.ColumnNotAuthorized);

        await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Explorer.GetRecordsAsync(CrmContextId, CustomersTableId,
            new GetRecordsInput { SortColumn = "InternalNotes" })));
    }

    [Fact]
    public async Task Record_details_by_key_and_browse_is_audited()
    {
        var record = await AsUserAsync(EngineerId, () => Explorer.GetRecordAsync(CrmContextId, CustomersTableId,
            new GetRecordInput { Key = new() { ["Id"] = "4" } }));
        record.Values["Name"].ShouldBe("Dan O'Brien");
        record.Values.ShouldNotContainKey("InternalNotes");

        var logs = await WithUnitOfWorkAsync(() => GetRequiredService<IRepository<DatabaseAccessAuditLog, Guid>>().GetListAsync());
        logs.ShouldContain(l => l.AccessType == DataAccessType.ViewRecord && l.UserId == EngineerId && l.DatabaseContextId == CrmContextId && l.RecordKey == "{\"Id\":\"4\"}");
    }

    [Fact]
    public async Task Discovery_never_grants_access()
    {
        var metadata = GetRequiredService<IMetadataAppService>();
        var discovered = await AsUserAsync(AdminId, () => metadata.DiscoverObjectsAsync(CrmContextId, "main"));
        discovered.Items.Select(o => o.Name).ShouldContain("AppSecrets");
        discovered.Items.Single(o => o.Name == "ActiveCustomers").ObjectType.ShouldBe(DatabaseObjectType.View);

        var imported = await AsUserAsync(AdminId, () => metadata.ImportTableAsync(CrmContextId, new ImportTableInput { SchemaName = "main", TableName = "AppSecrets" }));
        imported.IsEnabled.ShouldBeFalse();
        imported.Columns.ShouldAllBe(c => !c.IsVisible && !c.IsEditable);

        var navigation = await AsUserAsync(EngineerId, () => Explorer.GetNavigationAsync(CrmContextId));
        navigation.Items.SelectMany(s => s.Tables).ShouldNotContain(t => t.TableName == "AppSecrets");
        var ex = await Should.ThrowAsync<BusinessException>(() => AsUserAsync(EngineerId, () => Explorer.GetRecordsAsync(CrmContextId, imported.Id, new GetRecordsInput())));
        ex.Code.ShouldBe(SupportalErrorCodes.TableNotAuthorized);
    }

    [Fact]
    public async Task Connection_test_succeeds_and_reports_no_secret()
    {
        var result = await AsUserAsync(AdminId, () => GetRequiredService<IDatabaseContextAppService>().TestConnectionAsync(CrmContextId));
        result.Success.ShouldBeTrue();
        result.ServerVersion!.ShouldStartWith("SQLite");
        result.Message.ShouldNotContain(CrmPath);

        GetRequiredService<TestSecretStore>().Set("crm-read", "Data Source=/nonexistent/dir/x.db;Mode=ReadOnly;Pooling=False");
        GetRequiredService<Supportal.TargetDatabases.IDatabaseSecretProvider>().Invalidate("config:crm-read");
        var failed = await AsUserAsync(AdminId, () => GetRequiredService<IDatabaseContextAppService>().TestConnectionAsync(CrmContextId));
        failed.Success.ShouldBeFalse();
        failed.Message.ShouldNotContain("nonexistent");
        failed.Availability.ShouldBe(DatabaseAvailabilityStatus.Unavailable);
    }
}
