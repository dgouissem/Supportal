using Microsoft.Extensions.Configuration;
using OpenIddict.Abstractions;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Uow;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Supportal.Data;

/// <summary>Registers the API scope and the Angular (public, code + PKCE) and Swagger clients.</summary>
public class OpenIddictDataSeedContributor : IDataSeedContributor, ITransientDependency
{
    private readonly IConfiguration _configuration;
    private readonly IOpenIddictApplicationManager _applicationManager;
    private readonly IOpenIddictScopeManager _scopeManager;

    public OpenIddictDataSeedContributor(
        IConfiguration configuration,
        IOpenIddictApplicationManager applicationManager,
        IOpenIddictScopeManager scopeManager)
    {
        _configuration = configuration;
        _applicationManager = applicationManager;
        _scopeManager = scopeManager;
    }

    [UnitOfWork]
    public virtual async Task SeedAsync(DataSeedContext context)
    {
        if (await _scopeManager.FindByNameAsync("Supportal") == null)
        {
            await _scopeManager.CreateAsync(new OpenIddictScopeDescriptor
            {
                Name = "Supportal",
                DisplayName = "Supportal API",
                Resources = { "Supportal" }
            });
        }

        var section = _configuration.GetSection("OpenIddict:Applications");

        var angularRoot = section["Supportal_App:RootUrl"]?.TrimEnd('/');
        if (!string.IsNullOrWhiteSpace(angularRoot))
        {
            await CreateClientAsync(
                clientId: section["Supportal_App:ClientId"] ?? "Supportal_App",
                displayName: "Supportal Angular",
                redirectUri: angularRoot,
                postLogoutRedirectUri: angularRoot,
                allowRefreshToken: true);
        }

        var swaggerRoot = section["Supportal_Swagger:RootUrl"]?.TrimEnd('/');
        if (!string.IsNullOrWhiteSpace(swaggerRoot))
        {
            await CreateClientAsync(
                clientId: section["Supportal_Swagger:ClientId"] ?? "Supportal_Swagger",
                displayName: "Supportal Swagger",
                redirectUri: $"{swaggerRoot}/swagger/oauth2-redirect.html",
                postLogoutRedirectUri: null,
                allowRefreshToken: false);
        }
    }

    private async Task CreateClientAsync(string clientId, string displayName, string redirectUri, string? postLogoutRedirectUri, bool allowRefreshToken)
    {
        if (await _applicationManager.FindByClientIdAsync(clientId) != null)
        {
            return;
        }

        var descriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = clientId,
            ClientType = ClientTypes.Public,
            ConsentType = ConsentTypes.Implicit,
            DisplayName = displayName,
            RedirectUris = { new Uri(redirectUri) },
            Permissions =
            {
                OpenIddictConstants.Permissions.Endpoints.Authorization,
                OpenIddictConstants.Permissions.Endpoints.Token,
                OpenIddictConstants.Permissions.Endpoints.EndSession,
                OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode,
                OpenIddictConstants.Permissions.ResponseTypes.Code,
                OpenIddictConstants.Permissions.Scopes.Email,
                OpenIddictConstants.Permissions.Scopes.Profile,
                OpenIddictConstants.Permissions.Scopes.Roles,
                OpenIddictConstants.Permissions.Prefixes.Scope + "Supportal"
            },
            Requirements = { Requirements.Features.ProofKeyForCodeExchange }
        };

        if (allowRefreshToken)
        {
            descriptor.Permissions.Add(OpenIddictConstants.Permissions.GrantTypes.RefreshToken);
            descriptor.Permissions.Add(OpenIddictConstants.Permissions.Prefixes.Scope + "offline_access");
        }

        if (postLogoutRedirectUri != null)
        {
            descriptor.PostLogoutRedirectUris.Add(new Uri(postLogoutRedirectUri));
        }

        await _applicationManager.CreateAsync(descriptor);
    }
}
