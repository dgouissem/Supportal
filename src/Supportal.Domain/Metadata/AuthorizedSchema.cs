using Volo.Abp.Domain.Entities.Auditing;

namespace Supportal.Metadata;

/// <summary>A schema explicitly approved for use in one database context.</summary>
public class AuthorizedSchema : FullAuditedAggregateRoot<Guid>
{
    public Guid DatabaseContextId { get; private set; }
    public string SchemaName { get; private set; } = default!;
    public string? Description { get; private set; }
    public bool IsEnabled { get; private set; }

    protected AuthorizedSchema()
    {
    }

    public AuthorizedSchema(Guid id, Guid databaseContextId, string schemaName, string? description = null) : base(id)
    {
        DatabaseContextId = databaseContextId;
        SchemaName = SqlIdentifier.Ensure(schemaName, nameof(schemaName));
        Description = description;
        IsEnabled = true;
    }

    public void Update(string? description, bool isEnabled)
    {
        Description = description?.Length > MetadataConsts.MaxDescriptionLength ? description[..MetadataConsts.MaxDescriptionLength] : description;
        IsEnabled = isEnabled;
    }
}
