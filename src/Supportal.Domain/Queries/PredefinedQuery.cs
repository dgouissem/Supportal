using System.Text.RegularExpressions;
using Supportal.Metadata;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Supportal.Queries;

/// <summary>
/// A catalog entry bound to exactly one database context. Its SQL lives in versions; only the approved
/// current version runs. Queries never move between contexts.
/// </summary>
public class PredefinedQuery : FullAuditedAggregateRoot<Guid>
{
    public Guid DatabaseContextId { get; private set; }
    public string Code { get; private set; } = default!;
    public string Name { get; private set; } = default!;
    public string? Description { get; private set; }
    public string? BusinessPurpose { get; private set; }
    public string? Category { get; private set; }
    public QueryKind Kind { get; private set; }
    public RiskLevel RiskLevel { get; private set; }
    public bool IsActive { get; private set; }
    public int TimeoutSeconds { get; private set; }
    public int MaxResultRows { get; private set; }
    public bool AllowExport { get; private set; }

    /// <summary>Optional extra ABP permission required to see and run this query.</summary>
    public string? RequiredPermission { get; private set; }

    /// <summary>Approved version that executes. Null until a version is approved.</summary>
    public int? CurrentVersionNumber { get; private set; }

    public ICollection<QueryVersion> Versions { get; private set; } = new List<QueryVersion>();

    protected PredefinedQuery()
    {
    }

    public PredefinedQuery(Guid id, Guid databaseContextId, string code, string name, QueryKind kind) : base(id)
    {
        DatabaseContextId = databaseContextId;
        Check.NotNullOrWhiteSpace(code, nameof(code), QueryConsts.MaxCodeLength);
        if (!Regex.IsMatch(code, QueryConsts.CodeRegex))
        {
            throw new ArgumentException($"Invalid query code '{code}'.", nameof(code));
        }

        Code = code;
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), QueryConsts.MaxNameLength);
        Kind = kind;
        RiskLevel = kind == QueryKind.Modification ? RiskLevel.High : RiskLevel.Low;
        TimeoutSeconds = 30;
        MaxResultRows = 1000;
    }

    public QueryVersion? CurrentVersion =>
        CurrentVersionNumber == null ? null : Versions.FirstOrDefault(v => v.VersionNumber == CurrentVersionNumber);

    public QueryVersion GetVersion(int versionNumber) =>
        Versions.FirstOrDefault(v => v.VersionNumber == versionNumber)
        ?? throw new BusinessException(SupportalErrorCodes.QueryNotFound).WithData("version", versionNumber);

    public void Update(
        string name,
        string? description,
        string? businessPurpose,
        string? category,
        RiskLevel riskLevel,
        int timeoutSeconds,
        int maxResultRows,
        bool allowExport,
        string? requiredPermission)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), QueryConsts.MaxNameLength);
        Description = Check.Length(description, nameof(description), QueryConsts.MaxDescriptionLength);
        BusinessPurpose = Check.Length(businessPurpose, nameof(businessPurpose), QueryConsts.MaxDescriptionLength);
        Category = Check.Length(category, nameof(category), QueryConsts.MaxCategoryLength);
        // Modification queries are never low risk.
        RiskLevel = Kind == QueryKind.Modification && riskLevel == RiskLevel.Low ? RiskLevel.Medium : riskLevel;
        TimeoutSeconds = Check.Range(timeoutSeconds, nameof(timeoutSeconds), 1, 600);
        MaxResultRows = Check.Range(maxResultRows, nameof(maxResultRows), 1, 50_000);
        AllowExport = allowExport;
        RequiredPermission = string.IsNullOrWhiteSpace(requiredPermission)
            ? null
            : Check.Length(requiredPermission, nameof(requiredPermission), QueryConsts.MaxPermissionNameLength);
    }

    public QueryVersion AddVersion(
        Guid versionId,
        QueryDefinitionType definitionType,
        string? sqlText,
        string? storedProcedureName,
        string? changeNote,
        string? expectedColumns,
        string? createdByUserName,
        IEnumerable<QueryParameter> parameters)
    {
        var number = Versions.Count == 0 ? 1 : Versions.Max(v => v.VersionNumber) + 1;
        var version = new QueryVersion(versionId, Id, number, definitionType, sqlText, storedProcedureName, changeNote, expectedColumns, createdByUserName);
        foreach (var parameter in parameters)
        {
            if (version.Parameters.Any(p => string.Equals(p.Name, parameter.Name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new BusinessException(SupportalErrorCodes.QueryParameterInvalid).WithData("name", parameter.Name);
            }

            version.Parameters.Add(parameter);
        }

        QuerySqlGuard.Validate(Kind, version);
        Versions.Add(version);
        return version;
    }

    public void SubmitVersion(int versionNumber)
    {
        GetVersion(versionNumber).SubmitForApproval();
    }

    /// <summary>
    /// Approves a version and makes it current. The caller (QueryManager) enforces that, for production contexts,
    /// the reviewer is not the author.
    /// </summary>
    public void ApproveVersion(int versionNumber, Guid reviewerId, string? reviewerName, string? comment, DateTime now)
    {
        var version = GetVersion(versionNumber);
        version.Approve(reviewerId, reviewerName, comment, now);
        foreach (var other in Versions.Where(v => v.VersionNumber != versionNumber))
        {
            other.Supersede();
        }

        CurrentVersionNumber = versionNumber;
    }

    public void RejectVersion(int versionNumber, Guid reviewerId, string? reviewerName, string? comment, DateTime now)
    {
        GetVersion(versionNumber).Reject(reviewerId, reviewerName, comment, now);
    }

    public void Activate()
    {
        if (CurrentVersionNumber == null)
        {
            throw new BusinessException(SupportalErrorCodes.QueryHasNoApprovedVersion).WithData("code", Code);
        }

        IsActive = true;
    }

    public void Deactivate() => IsActive = false;
}
