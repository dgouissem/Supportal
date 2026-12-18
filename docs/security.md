# Security notes and known limitations

## Guarantees

- **No free-form SQL.** Stored procedures can be used only as predefined queries, by name. Engineers can't send SQL. Explorer and correction SQL is generated from allowlisted, quoted identifiers and parameters. Predefined query text is written by people with `Queries.Manage`. `QuerySqlGuard` rejects the following:
  - more than one statement (comments and string literals are ignored when checking);
  - DDL and security statements (`DROP`, `ALTER`, `CREATE`, `TRUNCATE`, `GRANT`, `DENY` and similar);
  - `USE`, `DBCC`, `BACKUP`, `RESTORE`, `KILL`, `SHUTDOWN`;
  - external data access (`OPENROWSET`, `OPENDATASOURCE`, `OPENQUERY`, `BULK`);
  - `xp_cmdshell`, `sp_configure`, `sp_executesql`, `WAITFOR`;
  - in read queries, any `EXEC`, `INSERT`, `UPDATE`, `DELETE`, `MERGE` or `SELECT ... INTO`.

  Production query versions need a second person's approval.
- **Read-only paths can't write.** Reads use the read credential, inside a transaction that is always rolled back.
- **Credentials stay in the vault.** Only secret references are stored. Resolved connection strings are never returned, logged or audited. Connection errors are reduced to safe error codes.
- **Context isolation.** Every operation names its context. Grants are checked for each context, and the permission cache is keyed by user and context. Connections are opened for each operation and never shared.
- **Writes are guarded.** They use one transaction per correction on one database, with optimistic concurrency, a maximum affected rows check with rollback, and approvals bound to the payload and context version. Nobody can approve their own request.
- **Sensitive data stays masked.** It is masked in the explorer, in exports, in correction diffs and in the audit log, unless the user has both the permission and the grant.
- **Audit.** Every read, export, query run, change and configuration edit is recorded with the user, context, incident reference and time.

## Known limitations

- **SQL Server is the only production adapter.** PostgreSQL, MySQL and Oracle exist in the provider enum and in the abstraction, but they have no adapter yet. SQLite is for development and tests only, and refuses Production contexts.
- **Corrections work on one row by primary key, or through an approved modification query.** There is no bulk edit in the UI.
- **Rate limiting is per host instance** (see [Deployment](deployment.md)).
- **No generated Angular proxies.** The Angular client (`SupportalApiService`) is written by hand, because `abp generate-proxy` needs the ABP CLI. Keep it in step with the controllers when the API changes.
- **ABP CLI tooling.** This solution was scaffolded without the ABP CLI. `tools/install-libs.mjs` replaces `abp install-libs`.
- **Angular state.** Values that change after an HTTP call must be signals, or the view won't refresh (see [Architecture](architecture.md)).
