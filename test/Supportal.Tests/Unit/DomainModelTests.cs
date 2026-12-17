using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Supportal.Corrections;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Supportal.TargetDatabases;
using Supportal.TargetDatabases.Providers.Sqlite;
using Supportal.TargetDatabases.Providers.SqlServer;
using Supportal.TargetDatabases.Secrets;
using Volo.Abp;
using Xunit;

namespace Supportal.Unit;

public class DatabaseContextTests
{
    private static DatabaseContext NewContext() =>
        new(Guid.NewGuid(), "BILLING-PROD", "Billing DB", "Billing", DatabaseEnvironment.Production, DatabaseProviderType.SqlServer, "sql01", "Billing");

    [Theory]
    [InlineData("Server=prod;Database=x;User Id=sa;Password=secret")]
    [InlineData("kv:")]
    [InlineData("vault:billing")]
    [InlineData("kv:billing read")]
    public void Rejects_anything_that_is_not_a_secret_reference(string reference)
    {
        var context = NewContext();
        Should.Throw<BusinessException>(() => context.SetSecretReference(SecretPurpose.Read, reference))
            .Code.ShouldBe(SupportalErrorCodes.SecretReferenceInvalid);
    }

    [Fact]
    public void Cannot_activate_without_read_credential_and_version_tracks_changes()
    {
        var context = NewContext();
        Should.Throw<BusinessException>(() => context.Activate()).Code.ShouldBe(SupportalErrorCodes.SecretReferenceMissing);

        var version = context.ConfigurationVersion;
        context.SetSecretReference(SecretPurpose.Read, "kv:billing-prod-read");
        context.Activate();
        context.ConfigurationVersion.ShouldBeGreaterThan(version);
        context.IsUsable.ShouldBeTrue();
    }

    [Fact]
    public void Archived_contexts_are_frozen_and_write_disabled()
    {
        var context = NewContext();
        context.Archive();
        context.IsWriteDisabled.ShouldBeTrue();
        Should.Throw<BusinessException>(() => context.EnableWrites()).Code.ShouldBe(SupportalErrorCodes.ContextArchived);
        Should.Throw<BusinessException>(() => context.Activate()).Code.ShouldBe(SupportalErrorCodes.ContextArchived);
    }
}

public class DataCorrectionRequestTests
{
    private static readonly Guid Requester = Guid.NewGuid();
    private static readonly Guid Approver = Guid.NewGuid();

    private static (DataCorrectionRequest Request, DatabaseContext Context) NewUpdate()
    {
        var context = new DatabaseContext(Guid.NewGuid(), "CRM", "CRM", "CRM", DatabaseEnvironment.Production, DatabaseProviderType.SqlServer, "s", "d");
        var table = new AuthorizedTable(Guid.NewGuid(), context.Id, Guid.NewGuid(), "dbo", "Customers", DatabaseObjectType.Table);
        var request = new DataCorrectionRequest(Guid.NewGuid(), context, CorrectionOperationType.Update, Requester, "req", "INC-1", "fix");
        request.SetRecordTarget(table, "{\"Id\":\"1\"}", new[] { new DataCorrectionDetail(Guid.NewGuid(), request.Id, "Status", "BLOCKED", "ACTIVE", false) });
        return (request, context);
    }

    [Fact]
    public void Requester_cannot_approve_own_request()
    {
        var (request, _) = NewUpdate();
        request.GetType().GetMethod("Submit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .Invoke(request, new object[] { RiskLevel.High, true });
        var approve = () => request.GetType().GetMethod("Approve", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .Invoke(request, new object?[] { Requester, "req", null, DateTime.UtcNow });
        var ex = Should.Throw<System.Reflection.TargetInvocationException>(approve);
        ((BusinessException)ex.InnerException!).Code.ShouldBe(SupportalErrorCodes.CorrectionSelfApproval);
    }

    [Fact]
    public void Changing_the_payload_after_approval_invalidates_it()
    {
        var (request, context) = NewUpdate();
        Invoke(request, "Submit", RiskLevel.High, true);
        Invoke(request, "Approve", Approver, "approver", "ok", DateTime.UtcNow);
        request.Status.ShouldBe(CorrectionStatus.Approved);

        request.SetReason("INC-2", "different ticket");

        request.Status.ShouldBe(CorrectionStatus.Draft);
        request.Approvals.Single().Decision.ShouldBe(ApprovalDecision.Invalidated);
    }

    [Fact]
    public void Tampered_details_are_detected_at_execution()
    {
        var (request, context) = NewUpdate();
        Invoke(request, "Submit", RiskLevel.High, true);
        Invoke(request, "Approve", Approver, "approver", "ok", DateTime.UtcNow);

        // Simulates a direct modification of stored values bypassing the aggregate (e.g. in the database).
        var detail = request.Details.Single();
        typeof(DataCorrectionDetail).GetProperty(nameof(DataCorrectionDetail.NewValue))!.SetValue(detail, "DELETED");

        var ex = Should.Throw<System.Reflection.TargetInvocationException>(() => Invoke(request, "StartExecution", context.ConfigurationVersion, Requester));
        ((BusinessException)ex.InnerException!).Code.ShouldBe(SupportalErrorCodes.CorrectionApprovalInvalidated);
    }

    [Fact]
    public void Context_reconfiguration_after_preparation_blocks_execution()
    {
        var (request, context) = NewUpdate();
        Invoke(request, "Submit", RiskLevel.Low, false);
        context.SetSecretReference(SecretPurpose.Write, "kv:another-credential");

        var ex = Should.Throw<System.Reflection.TargetInvocationException>(() => Invoke(request, "StartExecution", context.ConfigurationVersion, Requester));
        ((BusinessException)ex.InnerException!).Code.ShouldBe(SupportalErrorCodes.ContextConfigurationChanged);
        request.Status.ShouldBe(CorrectionStatus.Draft);
    }

    private static void Invoke(object target, string method, params object?[] args) =>
        target.GetType().GetMethod(method, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(target, args);
}

public class MetadataModelTests
{
    [Theory]
    [InlineData("Customers", true)]
    [InlineData("Order Lines", true)]
    [InlineData("x]; DROP TABLE y; --", false)]
    [InlineData("a\"b", false)]
    [InlineData("1abc", false)]
    [InlineData("", false)]
    public void Identifiers_are_allowlisted(string identifier, bool valid) => SqlIdentifier.IsValid(identifier).ShouldBe(valid);

    [Fact]
    public void Dialects_quote_identifiers()
    {
        new SqlServerDialect().QualifiedTableName("dbo", "Order Lines").ShouldBe("[dbo].[Order Lines]");
        new SqliteDialect().QualifiedTableName("main", "Customers").ShouldBe("\"main\".\"Customers\"");
        Should.Throw<BusinessException>(() => new SqlServerDialect().QuoteIdentifier("x]; DROP TABLE y; --"));
    }

    [Fact]
    public void Views_are_always_read_only_and_writes_need_a_key()
    {
        var view = new AuthorizedTable(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "dbo", "V", DatabaseObjectType.View);
        view.Configure("V", null, true, TableOperations.All, RiskLevel.Low, 10, 1, false, null);
        view.AllowedOperations.ShouldBe(TableOperations.View);

        var table = new AuthorizedTable(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "dbo", "T", DatabaseObjectType.Table);
        table.UpsertColumn(Guid.NewGuid(), "Name", "nvarchar(50)", ColumnDataKind.String, 50, false, false, false, 1);
        Should.Throw<BusinessException>(() => table.Configure("T", null, true, TableOperations.Update, RiskLevel.Low, 10, 1, false, null))
            .Code.ShouldBe(SupportalErrorCodes.PrimaryKeyRequired);
    }

    [Fact]
    public void Imported_columns_start_hidden_and_read_only()
    {
        var table = new AuthorizedTable(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "dbo", "T", DatabaseObjectType.Table);
        var column = table.UpsertColumn(Guid.NewGuid(), "Name", "nvarchar(50)", ColumnDataKind.String, 50, false, false, false, 1);
        table.IsEnabled.ShouldBeFalse();
        column.IsVisible.ShouldBeFalse();
        column.CanUpdate.ShouldBeFalse();
    }
}

public class SecretAndProviderTests
{
    private sealed class CountingStore : IDatabaseSecretStore
    {
        public string Value = "v1";
        public int Reads;
        public string Prefix => "kv";
        public bool IsEnabled => true;
        public Task<string?> GetAsync(string name, CancellationToken cancellationToken)
        {
            Reads++;
            return Task.FromResult<string?>(Value);
        }
    }

    [Fact]
    public async Task Secrets_are_cached_and_rotation_is_picked_up_after_invalidation()
    {
        var store = new CountingStore();
        var provider = new CompositeDatabaseSecretProvider(new[] { store }, Options.Create(new SupportalTargetDatabaseOptions()));

        (await provider.GetSecretAsync("kv:billing")).ShouldBe("v1");
        (await provider.GetSecretAsync("kv:billing")).ShouldBe("v1");
        store.Reads.ShouldBe(1);

        store.Value = "v2"; // rotated in the vault
        provider.Invalidate("kv:billing");
        (await provider.GetSecretAsync("kv:billing")).ShouldBe("v2");
    }

    [Fact]
    public async Task Unknown_or_malformed_references_are_rejected()
    {
        var provider = new CompositeDatabaseSecretProvider(new[] { new CountingStore() }, Options.Create(new SupportalTargetDatabaseOptions()));
        (await Should.ThrowAsync<BusinessException>(() => provider.GetSecretAsync("env:X"))).Code.ShouldBe(SupportalErrorCodes.SecretReferenceInvalid);
        (await Should.ThrowAsync<BusinessException>(() => provider.GetSecretAsync("Server=x;Password=y"))).Code.ShouldBe(SupportalErrorCodes.SecretReferenceInvalid);
    }

    [Fact]
    public void Sqlite_adapter_is_never_production_ready_and_sql_server_enforces_encryption()
    {
        new SqliteDatabaseProvider().IsProductionReady.ShouldBeFalse();

        var sqlServer = new SqlServerDatabaseProvider(Options.Create(new SupportalTargetDatabaseOptions { RequireEncryptedConnections = true }));
        var context = new ResolvedDatabaseContext(Guid.NewGuid(), "C", "C", "A", DatabaseEnvironment.Production, DatabaseProviderType.SqlServer, 1,
            DatabaseAccessIntent.Read, "kv:x", 7, 30, 60, 100, 25, 1);
        using var connection = sqlServer.CreateConnection("Server=sql01;Database=Billing;User Id=reader;Password=p;Encrypt=False", context);
        var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection.ConnectionString);
        builder.Encrypt.ShouldBe(Microsoft.Data.SqlClient.SqlConnectionEncryptOption.Mandatory);
        builder.ApplicationIntent.ShouldBe(Microsoft.Data.SqlClient.ApplicationIntent.ReadOnly);
        builder.ConnectTimeout.ShouldBe(7);
    }

    [Fact]
    public void Provider_errors_are_translated_without_leaking_details()
    {
        var provider = new SqliteDatabaseProvider();
        var translated = provider.TranslateException(new InvalidOperationException("Data Source=/secret/path.db failed"));
        translated.ShouldBeOfType<TargetDatabaseException>();
        translated.Message.ShouldNotContain("secret");
    }
}
