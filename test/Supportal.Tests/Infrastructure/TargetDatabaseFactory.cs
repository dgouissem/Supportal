using Microsoft.Data.Sqlite;

namespace Supportal.Infrastructure;

/// <summary>Creates throw-away SQLite target databases with known content.</summary>
public static class TargetDatabaseFactory
{
    public static string CreateCrm()
    {
        var path = NewPath("crm");
        Execute(path, @"
CREATE TABLE Customers (
    Id INTEGER PRIMARY KEY,
    Name TEXT NOT NULL,
    Email TEXT,
    Status TEXT NOT NULL,
    CreditLimit NUMERIC,
    Ssn TEXT,
    InternalNotes TEXT,
    RowVersion INTEGER NOT NULL DEFAULT 1
);
CREATE TABLE AppSecrets (Id INTEGER PRIMARY KEY, Secret TEXT);
CREATE VIEW ActiveCustomers AS SELECT Id, Name FROM Customers WHERE Status = 'ACTIVE';
INSERT INTO Customers (Id, Name, Email, Status, CreditLimit, Ssn, InternalNotes) VALUES
 (1, 'Alice Martin', 'alice@example.com', 'ACTIVE', 1000, '111-22-3333', 'vip'),
 (2, 'Bob Stone', 'bob@example.com', 'BLOCKED', 500, '222-33-4444', 'fraud check'),
 (3, 'Carol 100% Real', 'carol@example.com', 'ACTIVE', 750, '333-44-5555', NULL),
 (4, 'Dan O''Brien', NULL, 'ACTIVE', 0, NULL, NULL),
 (5, 'Eve_Underscore', 'eve@example.com', 'PENDING', 250, NULL, NULL);
INSERT INTO AppSecrets (Id, Secret) VALUES (1, 'top-secret');
");
        return path;
    }

    public static string CreateBilling()
    {
        var path = NewPath("billing");
        Execute(path, @"
CREATE TABLE Invoices (
    InvoiceNo TEXT NOT NULL,
    Line INTEGER NOT NULL,
    Amount NUMERIC NOT NULL,
    Status TEXT NOT NULL,
    PRIMARY KEY (InvoiceNo, Line)
);
INSERT INTO Invoices (InvoiceNo, Line, Amount, Status) VALUES
 ('INV-1', 1, 100, 'OPEN'),
 ('INV-1', 2, 50, 'OPEN'),
 ('INV-2', 1, 75, 'OPEN'),
 ('INV-3', 1, 20, 'PAID');
");
        return path;
    }

    public static string ConnectionString(string path) => $"Data Source={path};Pooling=False";

    public static object? Scalar(string path, string sql)
    {
        using var connection = new SqliteConnection(ConnectionString(path));
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    public static void Execute(string path, string sql)
    {
        using var connection = new SqliteConnection(ConnectionString(path));
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static string NewPath(string name)
    {
        var directory = Path.Combine(Path.GetTempPath(), "supportal-tests");
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, $"{name}-{Guid.NewGuid():N}.db");
    }
}
