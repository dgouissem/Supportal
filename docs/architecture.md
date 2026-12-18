# Architecture

Supportal is a layered ABP solution. Its own state lives in a single SQL Server database managed by EF Core migrations. Target databases are reached only through a provider abstraction that opens a new connection for each operation.

```
angular/                         ABP Angular UI (standalone components, signals)
src/Supportal.HttpApi.Host       ASP.NET Core host, OpenIddict server, rate limiting, Swagger
src/Supportal.HttpApi            REST controllers (/api/supportal/...)
src/Supportal.Application        Application services: permission checks, DTO mapping, orchestration
src/Supportal.Application.Contracts  DTOs and service interfaces
src/Supportal.Domain             Entities, domain services, target database abstractions
src/Supportal.Domain.Shared      Enums, constants, error codes, localization, permission names
src/Supportal.EntityFrameworkCore    SupportalDbContext (Supportal's own data only) and migrations
src/Supportal.TargetDatabases    Provider adapters (SQL Server, SQLite), secret stores, SQL safety
src/Supportal.DbMigrator         Applies migrations and seeds roles and clients
test/Supportal.Tests             Integration tests against real SQLite target databases
```

## Main concepts

| Concept | Where | Notes |
|---|---|---|
| `DatabaseContext` | Domain/DatabaseContexts | Code, environment, provider, status, limits, kill switches, secret references and a `ConfigurationVersion` that increases on every change. |
| `DatabaseContextPermission` | Domain/DatabaseContexts | A per-context grant for a user or role: read, write, delete, execute queries, approve, view sensitive data. |
| `AuthorizedSchema`, `AuthorizedTable`, `AuthorizedColumn` | Domain/Metadata | The allowlist. Tables and columns that are not imported do not exist as far as Supportal is concerned. |
| `PredefinedQuery`, `QueryVersion`, `QueryParameter` | Domain/Queries | Versioned SQL with typed parameters. A version must be approved before it can run. |
| `DataCorrectionRequest` | Domain/Corrections | One proposed change, with its original values, concurrency tokens, risk, payload hash and status history. |
| `WriteSafetyChecker`, `OperationRiskPolicy`, `DatabaseProviderConfiguration` | Domain/Safety, Domain/Corrections | Global kill switches (ABP settings), admin-defined rules that can only raise risk, and provider switches. |
| `DatabaseAccessAuditLog`, `DataModificationAuditLog`, `QueryExecutionLog` | Domain/Auditing, Domain/Queries | Supportal's own audit trail, alongside ABP's request audit log. |

## Talking to target databases

`ITargetDatabaseProvider` (in `Supportal.Domain/TargetDatabases`) is the only way to reach a target database. It covers:

- discovering the schema,
- reading pages of rows,
- reading one row by its key,
- running a read-only query,
- running a guarded write.

`TargetDatabaseConnectionFactory` resolves the context's secret reference for the requested access intent (read or write), then asks the matching adapter to open a new connection. Nothing is cached per user or kept across contexts, and there is no shared `DbContext` whose connection string is switched.

SQL is built by the adapter's dialect from allowlisted identifiers, which are quoted, and parameters. Only predefined query text is written by people. It is checked by `QuerySqlGuard` when it is saved, and runs:

- in a read-only transaction that is always rolled back, if it is a read query;
- through an approved correction, if it is a modification query.

Writes run in one transaction on the target database. If the number of affected rows exceeds the context's maximum, the transaction is rolled back. There are never transactions that span two databases.

## A data correction, step by step

1. **Prepare.** The engineer edits a record, or fills in a modification query's parameters. Supportal:
   - checks the global permission, the per-context grant and the kill switches;
   - validates values against column rules;
   - reads the current row;
   - stores its original values and concurrency token columns.
2. **Assess.** `RiskClassifier` sets the risk level from the environment, the operation, `AlwaysRequireApproval` and any `RiskPolicy` rules.
3. **Submit.** Low risk needs no approval. On production, the engineer types the context code to confirm. Medium and High risk go to the approval queue.
4. **Approve.** Someone other than the requester with the approve permission and grant approves or rejects. The approval stores the payload hash and the context's configuration version.
5. **Execute.** Only the requester can apply the change. `DataCorrectionManager.ExecuteAsync`:
   - rechecks the kill switches;
   - rechecks the payload hash and configuration version;
   - runs the write with the original values or concurrency tokens in the `WHERE` clause.

   If the row has changed, or more rows than allowed would change, the write is rolled back and the request is marked Failed with the reason.

Execution uses three separate units of work: mark the request as executing, run the write on the target, then record the result. This keeps the status visible and auditable even if the write fails. For the same reason, it refuses to run inside an ambient transactional unit of work, and the controller actions are marked `[UnitOfWork(isTransactional: false)]`.

## Angular app

The app is the official ABP Angular template with LeptonX Lite, without tenant management, plus Supportal's feature pages under `angular/src/app/features`.

- `SupportalApiService` is a typed client over ABP's `RestService`.
- The selected context is kept in `ContextStateService`, which lasts for the browser session and is checked again with the server when the page reloads.
- Every request carries the context id explicitly.

State that changes after an HTTP call is held in signals. In this app, plain fields set in subscription callbacks did not reliably refresh the view, so templates read signals (and modals bind `[visible]` to a signal).
