using System;
using System.IO;
using Microsoft.Data.Sqlite;

/// <summary>
/// Applies the idempotent database schema without replacing existing data.
/// </summary>
public sealed class DatabaseInitializer
{
    private readonly DatabaseConnection databaseConnection;
    private readonly string schemaPath;

    public DatabaseInitializer(DatabaseConnection databaseConnection, string? schemaPath = null)
    {
        this.databaseConnection = databaseConnection ??
            throw new ArgumentNullException(nameof(databaseConnection));
        this.schemaPath = schemaPath ?? Path.Combine(AppContext.BaseDirectory,
            "Persistence", "schema.sql");
    }

    public void Initialize()
    {
        if (!File.Exists(schemaPath))
            throw new FileNotFoundException("Database schema file was not found.", schemaPath);

        string schema = File.ReadAllText(schemaPath);
        using SqliteConnection connection = databaseConnection.CreateConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();

        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = schema;
        command.ExecuteNonQuery();
        transaction.Commit();
    }

}
