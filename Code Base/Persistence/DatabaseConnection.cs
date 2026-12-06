using System;
using System.IO;
using Microsoft.Data.Sqlite;

/// <summary>
/// Creates SQLite connections for the application database.
/// </summary>
public sealed class DatabaseConnection
{
    private const string DatabaseFileName = "appointment_system.db";

    public string DatabasePath { get; }

    public DatabaseConnection(string? databasePath = null)
    {
        DatabasePath = Path.GetFullPath(databasePath ?? Path.Combine(
            AppContext.BaseDirectory, "Data", DatabaseFileName));
    }

    public SqliteConnection CreateConnection()
    {
        string? directory = Path.GetDirectoryName(DatabasePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var connection = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = DatabasePath,
                ForeignKeys = true
            }.ToString());

        connection.Open();
        return connection;
    }
}
