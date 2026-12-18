# Getting started

This sets up a local SQL Server in Docker, Supportal's own database, a demo target database called **CrmDemo**, the API host and the Angular app.

## Prerequisites

- .NET SDK 10
- Node.js 20 or later with npm
- Docker, for the development SQL Server. You can also use any SQL Server 2019+ instance; just change the connection strings.

## 1. Start SQL Server

```bash
docker compose -f docker-compose.dev.yml up -d
```

This starts SQL Server 2022 on `localhost,1433` with the development `sa` password `Supp0rtal!Dev`, and mounts `samples/` at `/samples` in the container.

## 2. Create the demo target database

```bash
docker exec -it $(docker compose -f docker-compose.dev.yml ps -q sql) \
  /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P 'Supp0rtal!Dev' -i /samples/crm-demo.sql
```

`samples/crm-demo.sql` can be run more than once. It creates:

- `dbo.Customers`, with a `RowVer rowversion` column, so you can see concurrency protection working.
- `dbo.OrderLines`, with a composite primary key.
- Two logins: `supportal_read` (db_datareader) and `supportal_write` (db_datareader and db_datawriter).

## 3. Create Supportal's own database

```bash
ConnectionStrings__Default='Server=localhost,1433;Database=Supportal;User Id=sa;Password=Supp0rtal!Dev;TrustServerCertificate=true' \
  dotnet run --project src/Supportal.DbMigrator
```

The migrator applies EF Core migrations to Supportal's database only. It seeds:

- the `admin` user (password `1q2w3E*`);
- the three roles: `support-engineer`, `support-approver` and `supportal-admin`;
- the OpenIddict clients;
- the provider switches.

It never creates database contexts or grants. Migrations are never run against target databases.

## 4. Run the API host

The host serves the ABP account pages, so it needs its client-side libraries first. The ABP CLI's `abp install-libs` does the same job; `tools/install-libs.mjs` is a plain Node replacement for environments that can't reach abp.io.

```bash
(cd src/Supportal.HttpApi.Host && npm install)
node tools/install-libs.mjs src/Supportal.HttpApi.Host
dotnet run --project src/Supportal.HttpApi.Host
```

The host listens on https://localhost:44320, and Swagger is at `/swagger`. `appsettings.Development.json` points at the Docker SQL Server. It also turns on `config:` secrets, so the demo credentials `crm-demo-read` and `crm-demo-write` can be read from configuration. Never do this outside development.

## 5. Run the Angular app

```bash
cd angular
npm install
npm start
```

Open http://localhost:4200 and sign in as `admin` / `1q2w3E*`.

## 6. Register CrmDemo

Follow [Onboarding a new database](onboarding-a-database.md) with these values:

| Field | Value |
|---|---|
| Code | `CRM-DEMO` |
| Provider | SQL Server |
| Environment | Development (or Production, to try the production safeguards) |
| Read secret | `config:crm-demo-read` |
| Write secret | `config:crm-demo-write` |

Then use **Identity management → Users** to create a support user with the `support-engineer` role. Grant that user access to the context on the context's **Access** tab, and sign in as them in a private window.
