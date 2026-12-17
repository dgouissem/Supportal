using Volo.Abp.Threading;

namespace Supportal.EntityFrameworkCore;

public static class SupportalEfCoreEntityExtensionMappings
{
    private static readonly OneTimeRunner OneTimeRunner = new();

    public static void Configure()
    {
        OneTimeRunner.Run(() =>
        {
            // Extension properties for ABP module entities can be mapped here.
        });
    }
}
