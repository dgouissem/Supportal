# Configuration and secrets

## Target database credentials

Supportal never stores a connection string. Each context holds up to two **secret references**: one for reads and one for writes. Each reference has the form `<store>:<name>` and must match `^(kv|env|config):[A-Za-z0-9][A-Za-z0-9_.-]{0,126}$`. A value that looks like a connection string is rejected, and the secret value is never returned by the API, written to logs or recorded in the audit log.

| Prefix | Store | When to use |
|---|---|---|
| `kv:name` | Azure Key Vault secret `name`, read with `DefaultAzureCredential` (managed identity in Azure) | Production. Enabled when `KeyVaultUri` is set. |
| `env:NAME` | Environment variable `NAME` | Platforms that inject secrets as environment variables (Kubernetes secrets, App Service settings). Enabled by default; turn off with `AllowEnvironmentSecrets: false`. |
| `config:name` | Host configuration key `TargetDatabaseSecrets:name`, for example from user-secrets | Local development only. Off unless `AllowConfigurationSecrets: true`. |

Resolved values are cached in memory for `SecretCacheDuration`, which defaults to 5 minutes. To rotate a credential, update the secret in its store: Supportal picks up the new value within that time, and you don't need to change the context.

To add another store, such as HashiCorp Vault or AWS Secrets Manager, implement `IDatabaseSecretStore` with a new prefix and register it. Then add the prefix to `DatabaseContextConsts.SecretReferenceRegex`.

## `Supportal:TargetDatabases`

| Key | Default | Meaning |
|---|---|---|
| `EnableSqliteProvider` | `false` | Registers the SQLite adapter. Development and tests only. It reports itself as not production-ready, so it can't be used for Production contexts. |
| `AllowConfigurationSecrets` | `false` | Allows `config:` references. |
| `AllowEnvironmentSecrets` | `true` | Allows `env:` references. |
| `KeyVaultUri` | empty | Azure Key Vault for `kv:` references. |
| `SecretCacheDuration` | `00:05:00` | How long a secret value is cached. |
| `RequireEncryptedConnections` | `true` | SQL Server connections are forced to `Encrypt=Mandatory`. Only turn this off for local containers. |
| `HealthCheckInterval` | `00:05:00` | Background availability check for active contexts. Set `00:00:00` to turn it off. |
| `ReadRetryCount` | `1` | Retries of transient failures on reads only. Writes are never retried. |

## Other settings

| Key | Meaning |
|---|---|
| `ConnectionStrings:Default` | Supportal's own database. Both the host and the DbMigrator need it. |
| `Supportal:RateLimiting:PermitsPerMinute` | Requests per minute per user to the endpoints that reach target databases (`/api/supportal/database-contexts/...` and `/api/supportal/corrections`). The default is 120. |
| `App:CorsOrigins`, `App:RedirectAllowedUrls`, `App:AngularUrl` | Where the Angular app is served. |
| `AuthServer:*` | OpenIddict server settings. In production, set `CertificatePassPhrase` and provide `openiddict.pfx` (see [Deployment](deployment.md)). |
| `Authentication:Oidc:*` | Optional external sign-in (Entra ID or any OIDC provider), shown on the login page. |
| `StringEncryption:DefaultPassPhrase` | ABP's string encryption key. **Change it in production.** |

## Runtime settings (in the UI)

Under **Supportal admin → Safety and providers**:

- **Emergency read-only.** Blocks every write and correction on every context, immediately.
- **Disable writes globally.**
- **Require an incident reference** for all writes.
- **Enable or disable each provider.**
- **Risk policies.** Rules that raise risk for a table, an operation or an environment. A policy can raise risk but never lower it.

Each context also has its own settings:

- whether writes are allowed;
- whether every change needs approval;
- whether an incident reference is required;
- the maximum rows read and the maximum rows affected;
- the query timeout.
