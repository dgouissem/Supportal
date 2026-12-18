# Permissions, roles and the approval workflow

## Two layers

An action is allowed only if **both** of these are true:

1. The user has the global ABP permission, for example `Supportal.Records.Update`.
2. The user, or one of their roles, has a grant on that specific context with the matching right (read, write, delete, execute queries, approve, view sensitive data).

Administrators manage contexts and metadata, but a context's data is out of their reach unless they also grant themselves access to it, which is audited.

## Permissions

| Permission | Allows |
|---|---|
| `Supportal.Dashboard` | Dashboard |
| `Supportal.DatabaseContexts` (`.Select`, `.Manage`, `.TestConnection`, `.ManagePermissions`) | See and select contexts; create, edit and activate them; test connections; manage grants |
| `Supportal.DataExplorer` | Data Explorer |
| `Supportal.Metadata` (`.Discover`, `.Manage`) | Schema discovery and import; table and column configuration |
| `Supportal.Queries` (`.Execute`, `.Export`, `.Manage`, `.Approve`) | Run and export predefined queries; author them; approve query versions |
| `Supportal.Records` (`.View`, `.Create`, `.Update`, `.Delete`, `.ViewSensitive`) | Read and prepare changes to records; see unmasked sensitive columns |
| `Supportal.DataCorrection` (`.Approve`) | Submit and run corrections; approve other people's corrections |
| `Supportal.AuditLogs` | Audit log |
| `Supportal.Configuration` (`.Safety`, `.RiskPolicies`, `.Providers`) | Kill switches, risk policies, provider switches |

## Default roles

The DbMigrator seeds these roles. Change them freely under **Identity management → Roles**.

- **support-engineer.** Browse, run queries and export, prepare and submit corrections.
- **support-approver.** Everything the engineer can do, plus approve corrections and query versions, and read the audit log.
- **supportal-admin.** Contexts, grants, metadata, query authoring, safety settings and the audit log. It has no data access by default.

## Risk levels

| Situation | Minimum risk |
|---|---|
| Any change on a non-production context | Low |
| Delete on any context | Medium |
| Create or update on Production | Medium |
| Delete or modification query on Production | High |
| Context set to "always require approval" | High |
| A matching risk policy | The policy's level, if higher |

- **Low** risk runs straight away. On Production, the engineer must type the context code to confirm.
- **Medium** and **High** risk need approval from someone else with `DataCorrection.Approve` and an approve grant on the context. Nobody can approve their own request.

## What voids an approval

An approved request still has to pass these checks when it runs. If any fails, nothing is written.

- **Payload.** The SHA-256 hash of the payload must match the approved hash. This covers the operation, table, key, values, original values and concurrency tokens.
- **Context configuration.** The context's configuration version must be the same as when it was approved, so any change to secrets, limits or flags since then voids the approval.
- **Kill switches.** Emergency read-only, global writes off or context writes off: the request stays Approved and can run once writes are enabled again.
- **The row itself.** If the row has changed since it was read, whether through its original values or its `rowversion` token, the request is marked Failed. The engineer reopens the record and prepares the change again.
- **Affected rows.** If the change would affect more rows than the maximum, it is rolled back and marked Failed.

Only the requester can run their approved request. Each step is written to the audit log.
