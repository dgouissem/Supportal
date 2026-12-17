using Supportal.Metadata;

namespace Supportal.TargetDatabases.Providers.SqlServer;

public class SqlServerDialect : ISqlDialect
{
    public string ParameterPrefix => "@";
    public char LikeEscapeCharacter => '\\';

    public string QuoteIdentifier(string identifier)
    {
        SqlIdentifier.Ensure(identifier, nameof(identifier));
        return "[" + identifier.Replace("]", "]]") + "]";
    }

    public string QualifiedTableName(string schema, string table) => QuoteIdentifier(schema) + "." + QuoteIdentifier(table);

    public string ApplyPaging(string orderedSelect, string skipParameter, string takeParameter) =>
        $"{orderedSelect} OFFSET {skipParameter} ROWS FETCH NEXT {takeParameter} ROWS ONLY";
}
