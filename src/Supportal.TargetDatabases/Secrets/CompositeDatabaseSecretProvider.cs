using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Supportal.DatabaseContexts;
using Volo.Abp;
using Volo.Abp.DependencyInjection;

namespace Supportal.TargetDatabases.Secrets;

/// <summary>
/// Dispatches secret references (<c>kv:name</c>, <c>env:NAME</c>, <c>config:name</c>) to the matching store and keeps a
/// short in-memory cache. Values are never logged or returned through any API.
/// </summary>
[ExposeServices(typeof(IDatabaseSecretProvider))]
public class CompositeDatabaseSecretProvider : IDatabaseSecretProvider, ISingletonDependency
{
    private readonly IEnumerable<IDatabaseSecretStore> _stores;
    private readonly SupportalTargetDatabaseOptions _options;
    private readonly ConcurrentDictionary<string, (string Value, DateTimeOffset Expires)> _cache = new();

    public CompositeDatabaseSecretProvider(IEnumerable<IDatabaseSecretStore> stores, IOptions<SupportalTargetDatabaseOptions> options)
    {
        _stores = stores;
        _options = options.Value;
    }

    public bool CanResolve(string secretReference) => FindStore(secretReference) != null;

    public async Task<string> GetSecretAsync(string secretReference, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(secretReference) || !Regex.IsMatch(secretReference, DatabaseContextConsts.SecretReferenceRegex))
        {
            throw new BusinessException(SupportalErrorCodes.SecretReferenceInvalid);
        }

        if (_cache.TryGetValue(secretReference, out var cached) && cached.Expires > DateTimeOffset.UtcNow)
        {
            return cached.Value;
        }

        var store = FindStore(secretReference) ?? throw new BusinessException(SupportalErrorCodes.SecretReferenceInvalid);
        var name = secretReference[(store.Prefix.Length + 1)..];
        var value = await store.GetAsync(name, cancellationToken);
        if (string.IsNullOrEmpty(value))
        {
            throw new BusinessException(SupportalErrorCodes.SecretNotFound);
        }

        _cache[secretReference] = (value, DateTimeOffset.UtcNow.Add(_options.SecretCacheDuration));
        return value;
    }

    public void Invalidate(string secretReference) => _cache.TryRemove(secretReference, out _);

    private IDatabaseSecretStore? FindStore(string secretReference)
    {
        var separator = secretReference.IndexOf(':');
        if (separator <= 0)
        {
            return null;
        }

        var prefix = secretReference[..separator];
        return _stores.FirstOrDefault(s => s.IsEnabled && string.Equals(s.Prefix, prefix, StringComparison.OrdinalIgnoreCase));
    }
}
