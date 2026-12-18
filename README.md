# Supportal

Supportal is an internal support portal built on ABP Framework. Support engineers use it to look at and correct data in many business databases, without anyone handing out connection strings or running ad-hoc SQL against production.

Each target database is registered as a **database context**. An engineer picks a context, browses the tables an administrator has allowed, runs reviewed predefined queries, and proposes data corrections. Supportal checks every correction for risk, asks for a second person's approval when needed, applies it in a single guarded transaction and writes it to the audit log.

![Dashboard](docs/screenshots/dashboard.png)

## What it does

- **Database contexts.** Each target database is configured with its environment (Development to Production), provider, read and write credentials (as secret references only), limits and kill switches.
- **Context isolation.** Every request names one context. Access is checked against both the global ABP permission and a per-context grant. Contexts never share a connection or a transaction.
- **Metadata and allowlists.** Discover the schema, import only the tables you choose, then mark columns as hidden, read-only, sensitive (masked) or editable.
- **Data Explorer.** Paged, filtered and sorted browsing of allowed tables. All SQL is generated with parameters, and read-only paths always roll back.
- **Predefined queries.** Versioned, parameterised queries. Production versions need a second person to approve them, run read-only, and can be exported to CSV.
- **Controlled changes.** Create, update and delete go through a correction request. The request keeps the original values and concurrency tokens, so if someone else changed the row first, the correction fails instead of overwriting their change.
- **Risk and approval.** Requests are Low, Medium or High risk. Production writes are at least Medium, and production deletes and modification queries are High. Nobody can approve their own request. An approval is bound to the exact payload and context version, so any later change voids it.
- **Production safety.** Emergency read-only, global and per-context write kill switches, typed confirmation of the context code, incident references, maximum affected rows and rate limiting.
- **Audit and dashboard.** Every view, query, change and configuration edit is recorded, with sensitive values masked.

| Data Explorer | Review before applying |
|---|---|
| ![Data Explorer](docs/screenshots/data-explorer.png) | ![Correction review](docs/screenshots/correction-review.png) |
| **Query catalog** | **Audit log** |
| ![Query catalog](docs/screenshots/query-catalog.png) | ![Audit logs](docs/screenshots/audit-logs.png) |

## Stack

- ABP Framework 10.7.1 on .NET 10, EF Core 10 and SQL Server for Supportal's own database
- OpenIddict authentication server in the API host, with optional external OIDC sign-in
- ABP Angular (Angular 21.2) with the LeptonX Lite theme
- SQL Server as the production target adapter. SQLite is included for development and tests only.

## Quick start

See [docs/getting-started.md](docs/getting-started.md). In short:

```bash
docker compose -f docker-compose.dev.yml up -d
docker exec -it $(docker compose -f docker-compose.dev.yml ps -q sql) \
  /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P 'Supp0rtal!Dev' -i /samples/crm-demo.sql
ConnectionStrings__Default='Server=localhost,1433;Database=Supportal;User Id=sa;Password=Supp0rtal!Dev;TrustServerCertificate=true' \
  dotnet run --project src/Supportal.DbMigrator
(cd src/Supportal.HttpApi.Host && npm install) && node tools/install-libs.mjs src/Supportal.HttpApi.Host
dotnet run --project src/Supportal.HttpApi.Host     # https://localhost:44320
cd angular && npm install && npm start              # http://localhost:4200, admin / 1q2w3E*
```

## Documentation

- [Getting started](docs/getting-started.md)
- [Architecture](docs/architecture.md)
- [Configuration and secrets](docs/configuration.md)
- [Onboarding a new database](docs/onboarding-a-database.md)
- [Permissions, roles and the approval workflow](docs/permissions-and-workflow.md)
- [Deployment](docs/deployment.md)
- [Security notes and known limitations](docs/security.md)

## Tests

```bash
dotnet test
```

The test project builds real SQLite target databases and covers context isolation, permissions, masking, SQL safety, the correction workflow (risk, approval, self-approval, payload binding, concurrency, kill switches) and the predefined query lifecycle.
