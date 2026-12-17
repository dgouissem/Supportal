using Shouldly;
using Supportal.Queries;
using Volo.Abp;
using Xunit;

namespace Supportal.Unit;

public class QuerySqlGuardTests
{
    private static PredefinedQuery NewQuery(QueryKind kind) => new(Guid.NewGuid(), Guid.NewGuid(), "q1", "Query", kind);

    private static QueryParameter Param(string name) => new(Guid.NewGuid(), Guid.NewGuid(), name, QueryParameterType.String, true, 1);

    private static void Add(QueryKind kind, string sql, params string[] parameters) =>
        NewQuery(kind).AddVersion(Guid.NewGuid(), QueryDefinitionType.Sql, sql, null, null, null, "admin", parameters.Select(Param));

    [Theory]
    [InlineData("SELECT * FROM Customers WHERE Status = @status")]
    [InlineData("WITH x AS (SELECT Id FROM Customers WHERE Status = @status) SELECT * FROM x;")]
    [InlineData("SELECT 'DROP TABLE x; DELETE' AS txt FROM Customers WHERE Status = @status -- UPDATE in a comment")]
    [InlineData("SELECT [Update], \"Delete\" FROM Customers /* insert */ WHERE Status = @status")]
    public void Accepts_safe_read_only_sql(string sql) => Should.NotThrow(() => Add(QueryKind.ReadOnly, sql, "status"));

    [Theory]
    [InlineData("SELECT * FROM Customers; DROP TABLE Customers")]
    [InlineData("SELECT * FROM Customers; SELECT * FROM AppSecrets")]
    [InlineData("DELETE FROM Customers")]
    [InlineData("UPDATE Customers SET Name = 'x'")]
    [InlineData("SELECT * INTO Backup FROM Customers")]
    [InlineData("EXEC sp_who")]
    [InlineData("SELECT * FROM OPENROWSET('x','y','z')")]
    [InlineData("SELECT 1; WAITFOR DELAY '00:00:10'")]
    [InlineData("SELECT * FROM Customers /* unterminated")]
    public void Rejects_dangerous_read_only_sql(string sql)
    {
        var ex = Should.Throw<BusinessException>(() => Add(QueryKind.ReadOnly, sql));
        ex.Code.ShouldBe(SupportalErrorCodes.QuerySqlRejected);
    }

    [Fact]
    public void Rejects_undeclared_parameters()
    {
        var ex = Should.Throw<BusinessException>(() => Add(QueryKind.ReadOnly, "SELECT * FROM Customers WHERE Id = @id"));
        ex.Data["reason"]!.ToString()!.ShouldContain("Undeclared");
    }

    [Fact]
    public void Rejects_unused_parameters()
    {
        Should.Throw<BusinessException>(() => Add(QueryKind.ReadOnly, "SELECT * FROM Customers", "status"));
    }

    [Fact]
    public void Modification_queries_allow_dml_but_not_ddl()
    {
        Should.NotThrow(() => Add(QueryKind.Modification, "UPDATE Invoices SET Status = 'PAID' WHERE InvoiceNo = @no", "no"));
        Should.Throw<BusinessException>(() => Add(QueryKind.Modification, "UPDATE Invoices SET Status = 'PAID'; DROP TABLE Invoices"));
        Should.Throw<BusinessException>(() => Add(QueryKind.Modification, "TRUNCATE TABLE Invoices"));
        Should.Throw<BusinessException>(() => Add(QueryKind.Modification, "SELECT * FROM Invoices"));
    }

    [Theory]
    [InlineData("dbo.usp_FixOrder", true)]
    [InlineData("usp_FixOrder", true)]
    [InlineData("dbo.usp; DROP TABLE x", false)]
    [InlineData("[dbo].[x]", false)]
    public void Validates_stored_procedure_names(string name, bool valid)
    {
        var query = NewQuery(QueryKind.ReadOnly);
        Action act = () => query.AddVersion(Guid.NewGuid(), QueryDefinitionType.StoredProcedure, null, name, null, null, "admin", Array.Empty<QueryParameter>());
        if (valid)
        {
            Should.NotThrow(act);
        }
        else
        {
            Should.Throw<BusinessException>(act);
        }
    }
}
