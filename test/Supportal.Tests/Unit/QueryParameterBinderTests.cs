using Shouldly;
using Supportal.Queries;
using Volo.Abp;
using Xunit;

namespace Supportal.Unit;

public class QueryParameterBinderTests
{
    private static QueryVersion Version(params QueryParameter[] parameters)
    {
        var query = new PredefinedQuery(Guid.NewGuid(), Guid.NewGuid(), "q1", "q", QueryKind.ReadOnly);
        var sql = "SELECT 1 FROM T WHERE " + string.Join(" AND ", parameters.Select(p => $"c = @{p.Name}"));
        return query.AddVersion(Guid.NewGuid(), QueryDefinitionType.Sql, sql, null, null, null, "a", parameters);
    }

    [Fact]
    public void Binds_typed_values()
    {
        var version = Version(
            new QueryParameter(Guid.NewGuid(), Guid.Empty, "id", QueryParameterType.Int32, true, 1, minValue: 1, maxValue: 100),
            new QueryParameter(Guid.NewGuid(), Guid.Empty, "since", QueryParameterType.Date, false, 2),
            new QueryParameter(Guid.NewGuid(), Guid.Empty, "flag", QueryParameterType.Boolean, false, 3, defaultValue: "true"));

        var bound = QueryParameterBinder.Bind(version, new Dictionary<string, string?> { ["id"] = "42", ["since"] = "2026-01-31" });
        bound["id"].ShouldBe(42);
        bound["since"].ShouldBe(new DateTime(2026, 1, 31));
        bound["flag"].ShouldBe(true);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("101")]
    [InlineData("abc")]
    [InlineData("1; DROP TABLE x")]
    public void Rejects_out_of_range_or_malformed(string value)
    {
        var version = Version(new QueryParameter(Guid.NewGuid(), Guid.Empty, "id", QueryParameterType.Int32, true, 1, minValue: 1, maxValue: 100));
        var ex = Should.Throw<BusinessException>(() => QueryParameterBinder.Bind(version, new Dictionary<string, string?> { ["id"] = value }));
        ex.Code.ShouldBe(SupportalErrorCodes.QueryParameterInvalid);
    }

    [Fact]
    public void Requires_required_parameters_and_rejects_unknown_ones()
    {
        var version = Version(new QueryParameter(Guid.NewGuid(), Guid.Empty, "status", QueryParameterType.String, true, 1, allowedValues: "A|B"));
        Should.Throw<BusinessException>(() => QueryParameterBinder.Bind(version, new Dictionary<string, string?>()))
            .Code.ShouldBe(SupportalErrorCodes.QueryParameterRequired);
        Should.Throw<BusinessException>(() => QueryParameterBinder.Bind(version, new Dictionary<string, string?> { ["status"] = "A", ["other"] = "1" }))
            .Code.ShouldBe(SupportalErrorCodes.QueryParameterUnknown);
        Should.Throw<BusinessException>(() => QueryParameterBinder.Bind(version, new Dictionary<string, string?> { ["status"] = "C" }))
            .Code.ShouldBe(SupportalErrorCodes.QueryParameterInvalid);
    }
}
