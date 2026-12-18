using Shouldly;
using Supportal.DatabaseContexts;
using Supportal.Infrastructure;
using Xunit;

namespace Supportal.Integration;

public class SmokeTests : SupportalTestBase
{
    [Fact]
    public async Task Scenario_is_configured()
    {
        var contexts = await AsUserAsync(EngineerId, () => GetRequiredService<IContextSelectionAppService>().GetAvailableAsync());
        contexts.Items.Select(c => c.Code).ShouldBe(new[] { "BILLING-PROD", "CRM-DEV" }, ignoreOrder: true);
    }
}
