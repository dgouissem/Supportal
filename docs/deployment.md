# Deployment

## Components

- **API host** (`src/Supportal.HttpApi.Host`). An ASP.NET Core app that serves the REST API, the OpenIddict authorization server and the account (login) pages.
- **Angular app** (`angular/`). Static files from `npm run build:prod` (`dist/Supportal/browser`). Serve them from any static host or CDN, with a fallback to `index.html`.
- **DbMigrator** (`src/Supportal.DbMigrator`). Run it once per release, before the new host starts. It needs DDL rights on Supportal's database only.
- **Supportal database.** SQL Server or Azure SQL.

## Production checklist

### Secrets

- Set `ConnectionStrings:Default` from a secret.
- Set `KeyVaultUri` and give the host's managed identity `get` access to the target-database secrets.
- Keep `AllowConfigurationSecrets` set to `false`.

### TLS

- Keep `RequireEncryptedConnections` set to `true`.
- Set `AuthServer:RequireHttpsMetadata` to `true`.
- Serve the host and the Angular app over HTTPS.

### Signing keys

Generate an OpenIddict signing and encryption certificate, and provide it as `openiddict.pfx` with `AuthServer:CertificatePassPhrase`:

```bash
dotnet dev-certs https -v -ep openiddict.pfx -p <passphrase>
```

ABP uses this certificate when not running in development.

### Other settings

- Set `StringEncryption:DefaultPassPhrase` to a random value.
- Set `App:SelfUrl`, `App:AngularUrl`, `App:CorsOrigins` and `App:RedirectAllowedUrls` to the real URLs.
- Update the `Supportal_App` client's `RootUrl` in the DbMigrator settings so the redirect URIs match.
- Set `EnableSqliteProvider` to `false`.
- Optionally configure `Authentication:Oidc` for company sign-in, and turn off local self-registration under **Settings → Account**.
- Change the seeded `admin` password straight away, or disable that user after creating named administrators.

## Scaling

The host is stateless apart from in-memory caches: secret values, and per-request permission results. You can run several instances behind a load balancer. If you do:

- Configure ABP's distributed cache with Redis (`Volo.Abp.Caching.StackExchangeRedis`), so that settings and permission changes reach every instance quickly.
- Replace the rate limiter with a gateway-level limit, because the built-in one counts per instance.

## Upgrades

1. Back up Supportal's database.
2. Run the DbMigrator. It applies EF Core migrations to Supportal's database only. It never touches target databases.
3. Deploy the host, then the Angular app.
