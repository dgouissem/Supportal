using Microsoft.EntityFrameworkCore;
using Supportal.Auditing;
using Supportal.Corrections;
using Supportal.DatabaseContexts;
using Supportal.Metadata;
using Supportal.Queries;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace Supportal.EntityFrameworkCore;

public static class SupportalDbContextModelCreatingExtensions
{
    private static string T(string name) => SupportalConsts.DbTablePrefix + name;

    public static void ConfigureSupportal(this ModelBuilder builder)
    {
        builder.Entity<DatabaseContext>(b =>
        {
            b.ToTable(T("DatabaseContexts"));
            b.ConfigureByConvention();
            b.Property(x => x.Code).IsRequired().HasMaxLength(DatabaseContextConsts.MaxCodeLength);
            b.Property(x => x.Name).IsRequired().HasMaxLength(DatabaseContextConsts.MaxNameLength);
            b.Property(x => x.Description).HasMaxLength(DatabaseContextConsts.MaxDescriptionLength);
            b.Property(x => x.ApplicationName).IsRequired().HasMaxLength(DatabaseContextConsts.MaxApplicationNameLength);
            b.Property(x => x.ServerIdentifier).IsRequired().HasMaxLength(DatabaseContextConsts.MaxServerIdentifierLength);
            b.Property(x => x.DatabaseName).IsRequired().HasMaxLength(DatabaseContextConsts.MaxDatabaseNameLength);
            b.Property(x => x.LastHealthCheckMessage).HasMaxLength(DatabaseContextConsts.MaxHealthMessageLength);
            b.HasIndex(x => x.Code).IsUnique();
            b.HasIndex(x => new { x.ApplicationName, x.Environment });
            b.HasMany(x => x.SecretReferences).WithOne().HasForeignKey(x => x.DatabaseContextId).IsRequired().OnDelete(DeleteBehavior.Cascade);
            b.Navigation(x => x.SecretReferences).UsePropertyAccessMode(PropertyAccessMode.Property);
            b.Ignore(x => x.IsProduction);
            b.Ignore(x => x.IsUsable);
            b.Ignore(x => x.DisplayPath);
        });

        builder.Entity<DatabaseConnectionSecretReference>(b =>
        {
            b.ToTable(T("DatabaseConnectionSecretReferences"));
            b.ConfigureByConvention();
            b.Property(x => x.SecretName).IsRequired().HasMaxLength(DatabaseContextConsts.MaxSecretReferenceLength);
            b.HasIndex(x => new { x.DatabaseContextId, x.Purpose }).IsUnique();
        });

        builder.Entity<DatabaseProviderConfiguration>(b =>
        {
            b.ToTable(T("DatabaseProviderConfigurations"));
            b.ConfigureByConvention();
            b.Property(x => x.Notes).HasMaxLength(1024);
            b.HasIndex(x => x.ProviderType).IsUnique();
        });

        builder.Entity<DatabaseContextConfigurationHistory>(b =>
        {
            b.ToTable(T("DatabaseContextConfigurationHistories"));
            b.ConfigureByConvention();
            b.Property(x => x.SnapshotJson).IsRequired();
            b.Property(x => x.ChangedByUserName).HasMaxLength(256);
            b.Property(x => x.Comment).HasMaxLength(1024);
            b.HasIndex(x => new { x.DatabaseContextId, x.ConfigurationVersion });
        });

        builder.Entity<DatabaseContextPermission>(b =>
        {
            b.ToTable(T("DatabaseContextPermissions"));
            b.ConfigureByConvention();
            b.Property(x => x.ProviderName).IsRequired().HasMaxLength(8);
            b.Property(x => x.ProviderKey).IsRequired().HasMaxLength(256);
            b.HasIndex(x => new { x.DatabaseContextId, x.ProviderName, x.ProviderKey }).IsUnique();
            b.HasIndex(x => new { x.ProviderName, x.ProviderKey });
        });

        builder.Entity<AuthorizedSchema>(b =>
        {
            b.ToTable(T("AuthorizedSchemas"));
            b.ConfigureByConvention();
            b.Property(x => x.SchemaName).IsRequired().HasMaxLength(MetadataConsts.MaxIdentifierLength);
            b.Property(x => x.Description).HasMaxLength(MetadataConsts.MaxDescriptionLength);
            b.HasIndex(x => new { x.DatabaseContextId, x.SchemaName });
        });

        builder.Entity<AuthorizedTable>(b =>
        {
            b.ToTable(T("AuthorizedTables"));
            b.ConfigureByConvention();
            b.Property(x => x.SchemaName).IsRequired().HasMaxLength(MetadataConsts.MaxIdentifierLength);
            b.Property(x => x.TableName).IsRequired().HasMaxLength(MetadataConsts.MaxIdentifierLength);
            b.Property(x => x.DisplayName).IsRequired().HasMaxLength(MetadataConsts.MaxDisplayNameLength);
            b.Property(x => x.Description).HasMaxLength(MetadataConsts.MaxDescriptionLength);
            b.Property(x => x.DefaultSortColumn).HasMaxLength(MetadataConsts.MaxIdentifierLength);
            b.HasIndex(x => new { x.DatabaseContextId, x.SchemaName, x.TableName });
            b.HasMany(x => x.Columns).WithOne().HasForeignKey(x => x.AuthorizedTableId).IsRequired().OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.OperationPermissions).WithOne().HasForeignKey(x => x.AuthorizedTableId).IsRequired().OnDelete(DeleteBehavior.Cascade);
            b.Ignore(x => x.QualifiedName);
            b.Ignore(x => x.PrimaryKeyColumns);
            b.Ignore(x => x.VisibleColumns);
        });

        builder.Entity<AuthorizedColumn>(b =>
        {
            b.ToTable(T("AuthorizedColumns"));
            b.ConfigureByConvention();
            b.Property(x => x.ColumnName).IsRequired().HasMaxLength(MetadataConsts.MaxIdentifierLength);
            b.Property(x => x.DisplayName).HasMaxLength(MetadataConsts.MaxDisplayNameLength);
            b.Property(x => x.DataType).IsRequired().HasMaxLength(MetadataConsts.MaxDataTypeLength);
            b.Property(x => x.ValidationRegex).HasMaxLength(MetadataConsts.MaxValidationRegexLength);
            b.HasIndex(x => new { x.AuthorizedTableId, x.ColumnName }).IsUnique();
            b.Ignore(x => x.CanUpdate);
            b.Ignore(x => x.CanSetOnCreate);
        });

        builder.Entity<TableOperationPermission>(b =>
        {
            b.ToTable(T("TableOperationPermissions"));
            b.ConfigureByConvention();
            b.Property(x => x.ProviderName).IsRequired().HasMaxLength(8);
            b.Property(x => x.ProviderKey).IsRequired().HasMaxLength(256);
            b.HasIndex(x => new { x.AuthorizedTableId, x.ProviderName, x.ProviderKey }).IsUnique();
        });

        builder.Entity<PredefinedQuery>(b =>
        {
            b.ToTable(T("PredefinedQueries"));
            b.ConfigureByConvention();
            b.Property(x => x.Code).IsRequired().HasMaxLength(QueryConsts.MaxCodeLength);
            b.Property(x => x.Name).IsRequired().HasMaxLength(QueryConsts.MaxNameLength);
            b.Property(x => x.Description).HasMaxLength(QueryConsts.MaxDescriptionLength);
            b.Property(x => x.BusinessPurpose).HasMaxLength(QueryConsts.MaxDescriptionLength);
            b.Property(x => x.Category).HasMaxLength(QueryConsts.MaxCategoryLength);
            b.Property(x => x.RequiredPermission).HasMaxLength(QueryConsts.MaxPermissionNameLength);
            b.HasIndex(x => new { x.DatabaseContextId, x.Code });
            b.HasMany(x => x.Versions).WithOne().HasForeignKey(x => x.PredefinedQueryId).IsRequired().OnDelete(DeleteBehavior.Cascade);
            b.Ignore(x => x.CurrentVersion);
        });

        builder.Entity<QueryVersion>(b =>
        {
            b.ToTable(T("QueryVersions"));
            b.ConfigureByConvention();
            b.Property(x => x.SqlText).HasMaxLength(QueryConsts.MaxSqlLength);
            b.Property(x => x.StoredProcedureName).HasMaxLength(QueryConsts.MaxStoredProcedureLength);
            b.Property(x => x.ChangeNote).HasMaxLength(QueryConsts.MaxChangeNoteLength);
            b.Property(x => x.ReviewComment).HasMaxLength(QueryConsts.MaxChangeNoteLength);
            b.Property(x => x.ExpectedColumns).HasMaxLength(2048);
            b.Property(x => x.CreatedByUserName).HasMaxLength(256);
            b.Property(x => x.ReviewedByUserName).HasMaxLength(256);
            b.HasIndex(x => new { x.PredefinedQueryId, x.VersionNumber }).IsUnique();
            b.HasMany(x => x.Parameters).WithOne().HasForeignKey(x => x.QueryVersionId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<QueryParameter>(b =>
        {
            b.ToTable(T("QueryParameters"));
            b.ConfigureByConvention();
            b.Property(x => x.Name).IsRequired().HasMaxLength(QueryConsts.MaxParameterNameLength);
            b.Property(x => x.DisplayName).HasMaxLength(256);
            b.Property(x => x.Description).HasMaxLength(1024);
            b.Property(x => x.DefaultValue).HasMaxLength(QueryConsts.MaxParameterValueLength);
            b.Property(x => x.ValidationRegex).HasMaxLength(512);
            b.Property(x => x.AllowedValues).HasMaxLength(QueryConsts.MaxAllowedValuesLength);
            b.Property(x => x.MinValue).HasPrecision(28, 8);
            b.Property(x => x.MaxValue).HasPrecision(28, 8);
        });

        builder.Entity<QueryExecutionLog>(b =>
        {
            b.ToTable(T("QueryExecutionLogs"));
            b.ConfigureByConvention();
            b.Property(x => x.DatabaseContextName).IsRequired().HasMaxLength(DatabaseContextConsts.MaxNameLength);
            b.Property(x => x.QueryCode).IsRequired().HasMaxLength(QueryConsts.MaxCodeLength);
            b.Property(x => x.UserName).HasMaxLength(256);
            b.Property(x => x.ErrorMessage).HasMaxLength(2000);
            b.Property(x => x.CorrelationId).HasMaxLength(64);
            b.HasIndex(x => new { x.DatabaseContextId, x.CreationTime });
            b.HasIndex(x => new { x.PredefinedQueryId, x.CreationTime });
            b.HasIndex(x => x.UserId);
        });

        builder.Entity<DataCorrectionRequest>(b =>
        {
            b.ToTable(T("DataCorrectionRequests"));
            b.ConfigureByConvention();
            b.Property(x => x.DatabaseContextName).IsRequired().HasMaxLength(DatabaseContextConsts.MaxNameLength);
            b.Property(x => x.ApplicationName).IsRequired().HasMaxLength(DatabaseContextConsts.MaxApplicationNameLength);
            b.Property(x => x.SchemaName).HasMaxLength(MetadataConsts.MaxIdentifierLength);
            b.Property(x => x.TableName).HasMaxLength(MetadataConsts.MaxIdentifierLength);
            b.Property(x => x.RecordKeyJson).HasMaxLength(CorrectionConsts.MaxRecordKeyLength);
            b.Property(x => x.ConcurrencyTokensJson).HasMaxLength(CorrectionConsts.MaxRecordKeyLength);
            b.Property(x => x.IncidentReference).IsRequired().HasMaxLength(CorrectionConsts.MaxIncidentReferenceLength);
            b.Property(x => x.Justification).IsRequired().HasMaxLength(CorrectionConsts.MaxJustificationLength);
            b.Property(x => x.RequesterUserName).HasMaxLength(256);
            b.Property(x => x.PayloadHash).IsRequired().HasMaxLength(CorrectionConsts.PayloadHashLength);
            b.Property(x => x.ExecutionError).HasMaxLength(CorrectionConsts.MaxErrorLength);
            b.Property(x => x.CorrelationId).HasMaxLength(64);
            b.HasIndex(x => new { x.DatabaseContextId, x.Status });
            b.HasIndex(x => x.RequesterId);
            b.HasIndex(x => x.IncidentReference);
            b.HasMany(x => x.Details).WithOne().HasForeignKey(x => x.DataCorrectionRequestId).IsRequired().OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.Approvals).WithOne().HasForeignKey(x => x.DataCorrectionRequestId).IsRequired().OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DataCorrectionDetail>(b =>
        {
            b.ToTable(T("DataCorrectionDetails"));
            b.ConfigureByConvention();
            b.Property(x => x.ColumnName).IsRequired().HasMaxLength(MetadataConsts.MaxIdentifierLength);
            b.Property(x => x.OldValue).HasMaxLength(CorrectionConsts.MaxValueLength);
            b.Property(x => x.NewValue).HasMaxLength(CorrectionConsts.MaxValueLength);
        });

        builder.Entity<DataCorrectionApproval>(b =>
        {
            b.ToTable(T("DataCorrectionApprovals"));
            b.ConfigureByConvention();
            b.Property(x => x.ApproverUserName).HasMaxLength(256);
            b.Property(x => x.Comment).HasMaxLength(CorrectionConsts.MaxCommentLength);
            b.Property(x => x.PayloadHash).IsRequired().HasMaxLength(CorrectionConsts.PayloadHashLength);
        });

        builder.Entity<OperationRiskPolicy>(b =>
        {
            b.ToTable(T("OperationRiskPolicies"));
            b.ConfigureByConvention();
            b.Property(x => x.Description).HasMaxLength(1024);
            b.HasIndex(x => new { x.Operation, x.IsEnabled });
        });

        builder.Entity<SupportIncidentReference>(b =>
        {
            b.ToTable(T("SupportIncidentReferences"));
            b.ConfigureByConvention();
            b.Property(x => x.Reference).IsRequired().HasMaxLength(CorrectionConsts.MaxIncidentReferenceLength);
            b.Property(x => x.Title).HasMaxLength(512);
            b.HasIndex(x => x.Reference).IsUnique();
        });

        builder.Entity<DataModificationAuditLog>(b =>
        {
            b.ToTable(T("DataModificationAuditLogs"));
            b.ConfigureByConvention();
            b.Property(x => x.UserName).HasMaxLength(256);
            b.Property(x => x.DatabaseContextName).IsRequired().HasMaxLength(DatabaseContextConsts.MaxNameLength);
            b.Property(x => x.ApplicationName).IsRequired().HasMaxLength(DatabaseContextConsts.MaxApplicationNameLength);
            b.Property(x => x.SchemaName).HasMaxLength(MetadataConsts.MaxIdentifierLength);
            b.Property(x => x.TableName).HasMaxLength(MetadataConsts.MaxIdentifierLength);
            b.Property(x => x.RecordKey).HasMaxLength(2048);
            b.Property(x => x.IncidentReference).HasMaxLength(CorrectionConsts.MaxIncidentReferenceLength);
            b.Property(x => x.ApprovalInfo).HasMaxLength(1024);
            b.Property(x => x.ErrorDetails).HasMaxLength(4000);
            b.Property(x => x.CorrelationId).HasMaxLength(64);
            b.HasIndex(x => new { x.DatabaseContextId, x.CreationTime });
            b.HasIndex(x => new { x.UserId, x.CreationTime });
            b.HasIndex(x => x.IncidentReference);
        });

        builder.Entity<DatabaseAccessAuditLog>(b =>
        {
            b.ToTable(T("DatabaseAccessAuditLogs"));
            b.ConfigureByConvention();
            b.Property(x => x.UserName).HasMaxLength(256);
            b.Property(x => x.DatabaseContextName).HasMaxLength(DatabaseContextConsts.MaxNameLength);
            b.Property(x => x.ApplicationName).HasMaxLength(DatabaseContextConsts.MaxApplicationNameLength);
            b.Property(x => x.SchemaName).HasMaxLength(MetadataConsts.MaxIdentifierLength);
            b.Property(x => x.TableName).HasMaxLength(MetadataConsts.MaxIdentifierLength);
            b.Property(x => x.RecordKey).HasMaxLength(2048);
            b.Property(x => x.Details).HasMaxLength(4000);
            b.Property(x => x.CorrelationId).HasMaxLength(64);
            b.HasIndex(x => new { x.DatabaseContextId, x.CreationTime });
            b.HasIndex(x => new { x.UserId, x.CreationTime });
        });
    }
}
