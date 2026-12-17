using Volo.Abp.Domain.Services;
using Volo.Abp.Users;

namespace Supportal;

public abstract class SupportalDomainService : DomainService
{
    protected ICurrentUser CurrentUser => LazyServiceProvider.LazyGetRequiredService<ICurrentUser>();
}
