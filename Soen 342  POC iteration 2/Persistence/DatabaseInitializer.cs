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
        // The original table only allowed Booked/Cancelled. Rebuild it atomically
        // when upgrading, preserving existing IDs and appointment data.
        command.CommandText = "SELECT sql FROM sqlite_master WHERE type='table' AND name='Appointments';";
        string? existingSql = command.ExecuteScalar() as string;
        if (existingSql is not null && !existingSql.Contains("AdditionalNotes", StringComparison.OrdinalIgnoreCase))
        {
            command.CommandText = "ALTER TABLE Appointments RENAME TO Appointments_Legacy;";
            command.ExecuteNonQuery();
            command.CommandText = schema;
            command.ExecuteNonQuery();
            command.CommandText = @"
                INSERT INTO Appointments (Id, PatientId, ProfessionalId, Start, End, ReferralType, Status, Method)
                SELECT Id, PatientId, ProfessionalId, Start, End, ReferralType, Status, Method
                FROM Appointments_Legacy;
                DROP TABLE Appointments_Legacy;";
            command.ExecuteNonQuery();
        }
        // Recreate indexes/triggers after dropping their legacy-table versions.
        command.CommandText = schema;
        command.ExecuteNonQuery();
        transaction.Commit();
    }

}
