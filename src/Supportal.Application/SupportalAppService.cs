using Supportal.Localization;
using Volo.Abp.Application.Services;

namespace Supportal;

public abstract class SupportalAppService : ApplicationService
{
    protected SupportalAppService()
    {
        LocalizationResource = typeof(SupportalResource);
    }
}
