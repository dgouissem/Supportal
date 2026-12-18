-- Demo target database for local development. Creates a small CRM schema and two logins:
-- supportal_read (db_datareader) and supportal_write (db_datareader + db_datawriter).
-- Run against the docker-compose SQL Server: see docs/getting-started.md.
IF DB_ID('CrmDemo') IS NULL CREATE DATABASE CrmDemo;
GO
USE CrmDemo;
GO
IF OBJECT_ID('dbo.Customers') IS NULL
BEGIN
    CREATE TABLE dbo.Customers (
        Id INT IDENTITY PRIMARY KEY,
        Name NVARCHAR(100) NOT NULL,
        Email NVARCHAR(200) NULL,
        Status VARCHAR(20) NOT NULL,
        CreditLimit DECIMAL(18,2) NULL,
        Ssn VARCHAR(11) NULL,
        RowVer ROWVERSION
    );
    INSERT INTO dbo.Customers (Name, Email, Status, CreditLimit, Ssn) VALUES
        ('Alice Martin', 'alice@example.com', 'ACTIVE', 1000, '111-22-3333'),
        ('Bob Stone', 'bob@example.com', 'BLOCKED', 500, '222-33-4444'),
        ('Carol 100% Real', 'carol@example.com', 'ACTIVE', 750, NULL);
END
GO
IF OBJECT_ID('dbo.OrderLines') IS NULL
BEGIN
    CREATE TABLE dbo.OrderLines (
        OrderNo VARCHAR(20) NOT NULL,
        Line INT NOT NULL,
        Sku VARCHAR(30) NOT NULL,
        Qty INT NOT NULL,
        CONSTRAINT PK_OrderLines PRIMARY KEY (OrderNo, Line)
    );
    INSERT INTO dbo.OrderLines VALUES ('SO-1', 1, 'SKU-A', 2), ('SO-1', 2, 'SKU-B', 1), ('SO-2', 1, 'SKU-A', 5);
END
GO
IF SUSER_ID('supportal_read') IS NULL CREATE LOGIN supportal_read WITH PASSWORD = 'Read!Passw0rd';
IF USER_ID('supportal_read') IS NULL CREATE USER supportal_read FOR LOGIN supportal_read;
ALTER ROLE db_datareader ADD MEMBER supportal_read;
IF SUSER_ID('supportal_write') IS NULL CREATE LOGIN supportal_write WITH PASSWORD = 'Write!Passw0rd';
IF USER_ID('supportal_write') IS NULL CREATE USER supportal_write FOR LOGIN supportal_write;
ALTER ROLE db_datareader ADD MEMBER supportal_write;
ALTER ROLE db_datawriter ADD MEMBER supportal_write;
GO
