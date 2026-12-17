using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Supportal.Data;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Supportal.Queries;
using Volo.Abp;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Testing;
using Volo.Abp.Uow;

namespace Supportal.Infrastructure;

/// <summary>
/// Builds a realistic scenario for every test: two target databases (CRM in Development, Billing in Production),
/// configured through the real application services, plus users with different grants.
/// </summary>
public abstract class SupportalTestBase : AbpIntegratedTest<SupportalTestModule>
{
    public static readonly Guid AdminId = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    public static readonly Guid EngineerId = Guid.Parse("00000000-0000-0000-0000-0000000000e1");
    public static readonly Guid OutsiderId = Guid.Parse("00000000-0000-0000-0000-0000000000e2");
    public static readonly Guid ApproverId = Guid.Parse("00000000-0000-0000-0000-0000000000a1");

    protected string CrmPath { get; }
    protected string BillingPath { get; }
    protected Guid CrmContextId { get; private set; }
    protected Guid BillingContextId { get; private set; }
    protected Guid CustomersTableId { get; private set; }
    protected Guid InvoicesTableId { get; private set; }
    protected Guid CustomersByStatusQueryId { get; private set; }
    protected Guid MarkInvoicePaidQueryId { get; private set; }

    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    protected SupportalTestBase()
    {
        CrmPath = TargetDatabaseFactory.CreateCrm();
        BillingPath = TargetDatabaseFactory.CreateBilling();
        var secrets = GetRequiredService<TestSecretStore>();
        secrets.Set("crm-read", TargetDatabaseFactory.ConnectionString(CrmPath));
        secrets.Set("crm-write", TargetDatabaseFactory.ConnectionString(CrmPath));
        secrets.Set("billing-read", TargetDatabaseFactory.ConnectionString(BillingPath));
        secrets.Set("billing-write", TargetDatabaseFactory.ConnectionString(BillingPath));

        Volo.Abp.Threading.AsyncHelper.RunSync(SetupScenarioAsync);
    }

    protected IDisposable AsUser(Guid id)
    {
        var (name, roles) = id switch
        {
            _ when id == AdminId => ("admin", new[] { "admin" }),
            _ when id == EngineerId => ("engineer", new[] { SupportalDataSeedContributor.EngineerRole }),
            _ when id == OutsiderId => ("outsider", new[] { SupportalDataSeedContributor.EngineerRole }),
            _ when id == ApproverId => ("approver", new[] { SupportalDataSeedContributor.ApproverRole }),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };

        var claims = new List<Claim>
        {
            new(AbpClaimTypes.UserId, id.ToString()),
            new(AbpClaimTypes.UserName, name)
        };
        claims.AddRange(roles.Select(r => new Claim(AbpClaimTypes.Role, r)));
        return GetRequiredService<ICurrentPrincipalAccessor>().Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")));
    }

    protected async Task<T> AsUserAsync<T>(Guid userId, Func<Task<T>> action)
    {
        using (AsUser(userId))
        {
            return await WithUnitOfWorkAsync(action);
        }
    }

    protected async Task AsUserAsync(Guid userId, Func<Task> action)
    {
        using (AsUser(userId))
        {
            await WithUnitOfWorkAsync(action);
        }
    }

    protected async Task<T> WithUnitOfWorkAsync<T>(Func<Task<T>> action)
    {
        using var scope = ServiceProvider.CreateScope();
        var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        using var uow = uowManager.Begin(requiresNew: true);
        var result = await action();
        await uow.CompleteAsync();
        return result;
    }

    protected async Task WithUnitOfWorkAsync(Func<Task> action)
    {
        await WithUnitOfWorkAsync(async () =>
        {
            await action();
            return true;
        });
    }

    private async Task SetupScenarioAsync()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var users = GetRequiredService<IIdentityUserRepository>();
            foreach (var (id, name) in new[] { (AdminId, "test-admin"), (EngineerId, "engineer"), (OutsiderId, "outsider"), (ApproverId, "approver") })
            {
                if (await users.FindAsync(id) == null)
                {
                    await users.InsertAsync(new IdentityUser(id, name, $"{name}@supportal.test"));
                }
            }
        });

        var providers = GetRequiredService<IDatabaseProviderAppService>();
        var contexts = GetRequiredService<IDatabaseContextAppService>();
        var metadata = GetRequiredService<IMetadataAppService>();
        var queries = GetRequiredService<IQueryManagementAppService>();

        await AsUserAsync(AdminId, async () =>
        {
            await providers.UpdateAsync(DatabaseProviderType.Sqlite, new UpdateDatabaseProviderConfigurationDto { IsEnabled = true, IsSecurityTested = true });

            var crm = await contexts.CreateAsync(new CreateUpdateDatabaseContextDto
            {
                Code = "CRM-DEV",
                Name = "CRM DB",
                ApplicationName = "CRM",
                Environment = DatabaseEnvironment.Development,
                ProviderType = DatabaseProviderType.Sqlite,
                ServerIdentifier = "local-file",
                DatabaseName = "crm",
                ReadSecretReference = "config:crm-read",
                WriteSecretReference = "config:crm-write",
                MaxAffectedRecords = 5
            });
            CrmContextId = crm.Id;
            await contexts.ActivateAsync(crm.Id, new ChangeContextStateInput());

            var billing = await contexts.CreateAsync(new CreateUpdateDatabaseContextDto
            {
                Code = "BILLING-PROD",
                Name = "Billing DB",
                ApplicationName = "Billing",
                Environment = DatabaseEnvironment.Production,
                ProviderType = DatabaseProviderType.Sqlite,
                ServerIdentifier = "local-file",
                DatabaseName = "billing",
                ReadSecretReference = "config:billing-read",
                WriteSecretReference = "config:billing-write",
                MaxAffectedRecords = 5
            });
            BillingContextId = billing.Id;
            await contexts.ActivateAsync(billing.Id, new ChangeContextStateInput());
        });

        await AsUserAsync(AdminId, async () =>
        {
            // CRM: Customers is readable and editable; Ssn is sensitive; InternalNotes stays hidden; AppSecrets is never imported.
            var customers = await metadata.ImportTableAsync(CrmContextId, new ImportTableInput { SchemaName = "main", TableName = "Customers" });
            CustomersTableId = customers.Id;
            var schema = (await metadata.GetSchemasAsync(CrmContextId)).Items.Single();
            await metadata.UpdateSchemaAsync(CrmContextId, schema.Id, new UpdateAuthorizedSchemaDto { IsEnabled = true });
            await metadata.UpdateColumnsAsync(CrmContextId, customers.Id, new List<UpdateAuthorizedColumnDto>
            {
                Column("Id", editable: false),
                Column("Name", editable: true, required: true),
                Column("Email", editable: true, regex: "^[^@\\s]+@[^@\\s]+$"),
                Column("Status", editable: true, required: true, regex: "^(ACTIVE|BLOCKED|PENDING)$"),
                Column("CreditLimit", editable: true),
                Column("Ssn", editable: true, sensitive: true)
            });
            await metadata.UpdateTableAsync(CrmContextId, customers.Id, new UpdateAuthorizedTableDto
            {
                DisplayName = "Customers",
                IsEnabled = true,
                AllowedOperations = TableOperations.All,
                RiskLevel = RiskLevel.Low,
                MaxResultCount = 100,
                MaxAffectedRecords = 1
            });

            // Billing: composite key, production.
            var invoices = await metadata.ImportTableAsync(BillingContextId, new ImportTableInput { SchemaName = "main", TableName = "Invoices" });
            InvoicesTableId = invoices.Id;
            var billingSchema = (await metadata.GetSchemasAsync(BillingContextId)).Items.Single();
            await metadata.UpdateSchemaAsync(BillingContextId, billingSchema.Id, new UpdateAuthorizedSchemaDto { IsEnabled = true });
            await metadata.UpdateColumnsAsync(BillingContextId, invoices.Id, new List<UpdateAuthorizedColumnDto>
            {
                Column("InvoiceNo", editable: false),
                Column("Line", editable: false),
                Column("Amount", editable: true),
                Column("Status", editable: true, required: true)
            });
            await metadata.UpdateTableAsync(BillingContextId, invoices.Id, new UpdateAuthorizedTableDto
            {
                DisplayName = "Invoices",
                IsEnabled = true,
                AllowedOperations = TableOperations.All,
                RiskLevel = RiskLevel.Low,
                MaxResultCount = 100,
                MaxAffectedRecords = 1
            });

            // Grants: the engineer gets both contexts, the outsider only reads Billing, the approver approves both.
            await contexts.SetPermissionAsync(CrmContextId, Grant(EngineerId, TableOperations.All, queries: true, export: true));
            await contexts.SetPermissionAsync(BillingContextId, Grant(EngineerId, TableOperations.All, queries: true));
            await contexts.SetPermissionAsync(BillingContextId, Grant(OutsiderId, TableOperations.View));
            await contexts.SetPermissionAsync(CrmContextId, Grant(ApproverId, TableOperations.All, queries: true, approve: true));
            await contexts.SetPermissionAsync(BillingContextId, Grant(ApproverId, TableOperations.All, queries: true, approve: true));

            // Read-only query on CRM (non-production: an admin may approve their own read-only version).
            var q1 = await queries.CreateAsync(CrmContextId, new CreatePredefinedQueryDto
            {
                Code = "customers-by-status",
                Name = "Customers by status",
                Kind = QueryKind.ReadOnly,
                Category = "Customers",
                AllowExport = true,
                InitialVersion = new CreateQueryVersionDto
                {
                    SqlText = "SELECT Id, Name, Status FROM Customers WHERE Status = @status ORDER BY Id",
                    Parameters = new() { new QueryParameterDto { Name = "status", DataType = QueryParameterType.String, IsRequired = true, AllowedValues = "ACTIVE|BLOCKED|PENDING" } }
                }
            });
            CustomersByStatusQueryId = q1.Id;
            await queries.ApproveVersionAsync(CrmContextId, q1.Id, 1, new ReviewQueryVersionDto());
            await queries.ActivateAsync(CrmContextId, q1.Id);

            var q2 = await queries.CreateAsync(BillingContextId, new CreatePredefinedQueryDto
            {
                Code = "mark-invoice-paid",
                Name = "Mark invoice paid",
                Kind = QueryKind.Modification,
                RiskLevel = RiskLevel.High,
                InitialVersion = new CreateQueryVersionDto
                {
                    SqlText = "UPDATE Invoices SET Status = 'PAID' WHERE InvoiceNo = @invoiceNo",
                    Parameters = new() { new QueryParameterDto { Name = "invoiceNo", DataType = QueryParameterType.String, IsRequired = true, ValidationRegex = "^INV-[0-9]+$" } }
                }
            });
            MarkInvoicePaidQueryId = q2.Id;
            await queries.SubmitVersionAsync(BillingContextId, q2.Id, 1);
        });

        // Four-eyes: the production modification query is approved by someone other than its author.
        await AsUserAsync(ApproverId, async () => await GetRequiredService<IQueryManagementAppService>()
            .ApproveVersionAsync(BillingContextId, MarkInvoicePaidQueryId, 1, new ReviewQueryVersionDto { Comment = "ok" }));
        await AsUserAsync(AdminId, async () => await queries.ActivateAsync(BillingContextId, MarkInvoicePaidQueryId));
    }

    private static UpdateAuthorizedColumnDto Column(string name, bool editable, bool required = false, bool sensitive = false, string? regex = null) => new()
    {
        ColumnName = name,
        IsVisible = true,
        IsDisplayColumn = true,
        IsEditable = editable,
        IsSensitive = sensitive,
        IsSearchable = !sensitive,
        IsFilterable = true,
        IsSortable = true,
        IsRequired = required,
        ValidationRegex = regex
    };

    private static SetDatabaseContextPermissionDto Grant(Guid userId, TableOperations operations, bool queries = false, bool export = false, bool approve = false) => new()
    {
        ProviderName = PermissionGrantProviderNames.User,
        ProviderKey = userId.ToString(),
        AllowedOperations = operations,
        CanExecuteQueries = queries,
        CanExportResults = export,
        CanApprove = approve
    };
}
