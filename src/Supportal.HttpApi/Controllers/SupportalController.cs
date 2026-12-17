using Supportal.Localization;
using Volo.Abp.AspNetCore.Mvc;

namespace Supportal.Controllers;

public abstract class SupportalController : AbpControllerBase
{
    protected SupportalController()
    {
        LocalizationResource = typeof(SupportalResource);
    }
}
