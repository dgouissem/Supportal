using System.Data;
using System.Data.Common;

namespace Supportal.TargetDatabases.Execution;

internal static class CommandBuilderExtensions
{
    public static DbParameter AddValue(this DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        switch (value)
        {
            case string s:
                parameter.DbType = DbType.String;
                // Bucketed sizes keep the server plan cache small without truncating values.
                parameter.Size = s.Length <= 256 ? 256 : s.Length <= 4000 ? 4000 : -1;
                break;
            case DateTime:
                parameter.DbType = DbType.DateTime2;
                break;
            case DateTimeOffset:
                parameter.DbType = DbType.DateTimeOffset;
                break;
            case byte[]:
                parameter.DbType = DbType.Binary;
                parameter.Size = -1;
                break;
        }

        command.Parameters.Add(parameter);
        return parameter;
    }
}
