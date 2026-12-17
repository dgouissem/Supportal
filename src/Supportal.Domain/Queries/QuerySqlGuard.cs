using System.Text;
using System.Text.RegularExpressions;
using Volo.Abp;

namespace Supportal.Queries;

/// <summary>
/// Static checks on administrator-authored SQL. This is a second line of defence: approved definitions,
/// least-privilege credentials and (for read-only queries) a rolled-back transaction are the first.
/// </summary>
public static class QuerySqlGuard
{
    private static readonly string[] AlwaysForbidden =
    {
        "DROP", "ALTER", "CREATE", "TRUNCATE", "GRANT", "REVOKE", "DENY", "BACKUP", "RESTORE", "SHUTDOWN",
        "DBCC", "OPENROWSET", "OPENDATASOURCE", "OPENQUERY", "BULK", "RECONFIGURE", "KILL", "USE",
        "XP_CMDSHELL", "SP_CONFIGURE", "SP_EXECUTESQL", "WAITFOR", "ATTACH", "DETACH", "PRAGMA", "COPY"
    };

    private static readonly string[] ForbiddenInReadOnly =
    {
        "INSERT", "UPDATE", "DELETE", "MERGE", "EXEC", "EXECUTE", "INTO", "CALL", "REPLACE", "UPSERT"
    };

    private static readonly Regex IdentifierToken = new(@"[A-Za-z_][A-Za-z0-9_]*", RegexOptions.Compiled);
    private static readonly Regex ParameterToken = new(@"(?<![A-Za-z0-9_@])@([A-Za-z_][A-Za-z0-9_]*)", RegexOptions.Compiled);
    private static readonly Regex ProcedureName = new(@"^[A-Za-z_][A-Za-z0-9_]{0,127}(\.[A-Za-z_][A-Za-z0-9_]{0,127})?$", RegexOptions.Compiled);

    public static void Validate(QueryKind kind, QueryVersion version)
    {
        if (version.DefinitionType == QueryDefinitionType.StoredProcedure)
        {
            if (version.StoredProcedureName == null || !ProcedureName.IsMatch(version.StoredProcedureName))
            {
                throw Rejected("Stored procedure name must be [schema.]name.");
            }

            return;
        }

        var sql = version.SqlText ?? string.Empty;
        var stripped = StripCommentsAndLiterals(sql);
        var trimmed = stripped.Trim().TrimEnd(';').Trim();

        if (trimmed.Contains(';'))
        {
            throw Rejected("Only a single statement is allowed.");
        }

        var tokens = IdentifierToken.Matches(trimmed).Select(m => m.Value.ToUpperInvariant()).ToList();
        if (tokens.Count == 0)
        {
            throw Rejected("Query is empty.");
        }

        var forbidden = tokens.FirstOrDefault(t => AlwaysForbidden.Contains(t));
        if (forbidden != null)
        {
            throw Rejected($"Keyword '{forbidden}' is not allowed.");
        }

        if (kind == QueryKind.ReadOnly)
        {
            if (tokens[0] != "SELECT" && tokens[0] != "WITH")
            {
                throw Rejected("Read-only queries must start with SELECT or WITH.");
            }

            var write = tokens.FirstOrDefault(t => ForbiddenInReadOnly.Contains(t));
            if (write != null)
            {
                throw Rejected($"Keyword '{write}' is not allowed in a read-only query.");
            }
        }
        else if (!new[] { "UPDATE", "DELETE", "INSERT", "MERGE", "WITH" }.Contains(tokens[0]))
        {
            throw Rejected("Modification queries must start with UPDATE, DELETE, INSERT, MERGE or WITH.");
        }

        // Every placeholder must be a declared parameter, and every declared parameter must be used.
        var used = ParameterToken.Matches(stripped).Select(m => m.Groups[1].Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var declared = version.Parameters.Select(p => p.Name).ToList();
        var undeclared = used.Where(u => !declared.Contains(u, StringComparer.OrdinalIgnoreCase)).ToList();
        if (undeclared.Count > 0)
        {
            throw Rejected($"Undeclared parameter(s): {string.Join(", ", undeclared)}.");
        }

        var unused = declared.Where(d => !used.Contains(d, StringComparer.OrdinalIgnoreCase)).ToList();
        if (unused.Count > 0)
        {
            throw Rejected($"Declared but unused parameter(s): {string.Join(", ", unused)}.");
        }
    }

    /// <summary>Removes comments and replaces quoted literals/identifiers with blanks so keyword checks see only code.</summary>
    public static string StripCommentsAndLiterals(string sql)
    {
        var sb = new StringBuilder(sql.Length);
        var i = 0;
        while (i < sql.Length)
        {
            var c = sql[i];
            var next = i + 1 < sql.Length ? sql[i + 1] : '\0';

            if (c == '-' && next == '-')
            {
                while (i < sql.Length && sql[i] != '\n')
                {
                    i++;
                }

                sb.Append(' ');
                continue;
            }

            if (c == '/' && next == '*')
            {
                var end = sql.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (end < 0)
                {
                    throw Rejected("Unterminated comment.");
                }

                i = end + 2;
                sb.Append(' ');
                continue;
            }

            if (c == '\'' || c == '"' || c == '[' || c == '`')
            {
                var close = c == '[' ? ']' : c;
                i++;
                while (true)
                {
                    if (i >= sql.Length)
                    {
                        throw Rejected("Unterminated literal.");
                    }

                    if (sql[i] == close)
                    {
                        if (i + 1 < sql.Length && sql[i + 1] == close)
                        {
                            i += 2;
                            continue;
                        }

                        break;
                    }

                    i++;
                }

                i++;
                // Quoted identifiers become a neutral token, string literals become an empty literal.
                sb.Append(c == '\'' ? " '' " : " Q ");
                continue;
            }

            sb.Append(c);
            i++;
        }

        return sb.ToString();
    }

    private static BusinessException Rejected(string reason) =>
        new BusinessException(SupportalErrorCodes.QuerySqlRejected).WithData("reason", reason);
}
