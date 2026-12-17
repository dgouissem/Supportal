using Volo.Abp;

namespace Supportal.TargetDatabases;

/// <summary>
/// Safe error raised for target-database failures. The message never contains connection strings,
/// server names or the SQL text; the original exception is kept only for server-side logs.
/// </summary>
public class TargetDatabaseException : BusinessException
{
    public TargetDatabaseException(string code, string safeMessage, Exception? innerException = null)
        : base(code, safeMessage, innerException: innerException)
    {
        WithData("reason", safeMessage);
    }
}
