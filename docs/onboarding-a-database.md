# Onboarding a new database

Onboarding a database has six steps.

## 1. Create least-privilege logins on the target

Create two logins, and never use an owner or `sa` account:

- **Read login.** `db_datareader`, or better, `SELECT` on only the schemas or tables support needs.
- **Write login.** Only if support needs to correct data. Give it `SELECT`, `INSERT`, `UPDATE` and `DELETE` on the specific tables, and no DDL.

```sql
CREATE LOGIN supportal_crm_read WITH PASSWORD = '<generated>';
CREATE USER supportal_crm_read FOR LOGIN supportal_crm_read;
GRANT SELECT ON SCHEMA::dbo TO supportal_crm_read;

CREATE LOGIN supportal_crm_write WITH PASSWORD = '<generated>';
CREATE USER supportal_crm_write FOR LOGIN supportal_crm_write;
GRANT SELECT, UPDATE ON dbo.Customers TO supportal_crm_write;
```

The read connection is used for browsing, discovery and read-only queries. The write connection is used only when an approved correction runs.

## 2. Store the connection strings as secrets

Put each full connection string in your secret store, for example Key Vault secrets `crm-prod-read` and `crm-prod-write`, with `Encrypt=True`. See [Configuration and secrets](configuration.md).

## 3. Create the context

Go to **Supportal admin → Database contexts → New context**:

- **Code.** A short, unique code such as `CRM-PROD`. It can't be changed later, and it is what engineers type to confirm production changes.
- **Environment.** Choose carefully: Production turns on every production safeguard.
- **Provider.** SQL Server.
- **Secrets.** `kv:crm-prod-read` and `kv:crm-prod-write`. Leave the write secret empty for a read-only context.
- **Limits.** Maximum rows per page, maximum affected rows, query timeout, writes allowed, always require approval, incident reference required.

A new context starts as **Draft**.

## 4. Test the connection

Use **Test connection** on the context page. It opens the read connection, runs `SELECT 1`, reports the server version and records the result. The write secret is checked the first time an approved change runs. Failures show a safe error code and never the connection string.

## 5. Import tables and configure columns

Go to **Tables and columns**, choose the context, and select **Discover**. Import only the tables support needs. Then, for each table:

- Set the display name and the default sort order. Choose whether create, update and delete are allowed.
- For each column, choose whether it is:
  - **visible**;
  - **read-only**;
  - **sensitive**, which masks it unless the user has both the `Records.ViewSensitive` permission and a grant with "view sensitive data";
  - **searchable** or **sortable**.

  Add validation if needed: required, or a regular expression. The column's maximum length and type are enforced from the schema.
- Primary keys and concurrency tokens (`rowversion`) are detected automatically and can't be edited.

When the target schema changes, use **Refresh columns** on the table to reload its columns from the database.

## 6. Grant access and activate

On the context's **Access** tab, grant users or roles:

- read
- write
- delete
- execute queries
- approve
- view sensitive data

A grant only takes effect when the user also has the matching global permission from their role (see [Permissions and workflow](permissions-and-workflow.md)).

Then select **Activate**. Only active contexts appear in the context selector.

## Optional: predefined queries

Go to **Supportal admin → Predefined queries**:

1. Write a parameterised query against this context and save it as a draft version.
2. Get it approved. On production contexts, someone other than the author must approve it.
3. Engineers can then run it from the **Query catalog**.

Modification queries never run from the catalog. They are always submitted as a data correction.
