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
        var appointmentColumns = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        command.CommandText = "PRAGMA table_info(Appointments);";
        using (SqliteDataReader reader = command.ExecuteReader())
            while (reader.Read()) appointmentColumns.Add(reader.GetString(1));
        foreach (string column in new[] { "Observations", "Diagnosis", "TreatmentRecommendations", "FollowUpRequirements" })
        {
            if (appointmentColumns.Contains(column)) continue;
            command.CommandText = $"ALTER TABLE Appointments ADD COLUMN {column} TEXT NULL;";
            command.ExecuteNonQuery();
        }
        command.CommandText = "PRAGMA table_info(Users);";
        bool hasProfessionalId = false;
        using (SqliteDataReader reader = command.ExecuteReader())
            while (reader.Read())
                if (string.Equals(reader.GetString(1), "ProfessionalId", StringComparison.OrdinalIgnoreCase))
                    hasProfessionalId = true;
        if (!hasProfessionalId)
        {
            command.CommandText = "ALTER TABLE Users ADD COLUMN ProfessionalId INTEGER NULL REFERENCES MedicalProfessionals(Id);";
            command.ExecuteNonQuery();
        }

        command.CommandText = "PRAGMA table_info(PatientDetails);";
        bool hasInsuranceNumber = false;
        bool hasLegacyPolicyNumber = false;
        using (SqliteDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                string column = reader.GetString(1);
                if (string.Equals(column, "InsuranceNumber", StringComparison.OrdinalIgnoreCase)) hasInsuranceNumber = true;
                if (string.Equals(column, "PrivateInsurancePolicyNumber", StringComparison.OrdinalIgnoreCase)) hasLegacyPolicyNumber = true;
            }
        }
        if (!hasInsuranceNumber)
        {
            command.CommandText = "ALTER TABLE PatientDetails ADD COLUMN InsuranceNumber TEXT NULL;";
            command.ExecuteNonQuery();
        }
        if (hasLegacyPolicyNumber)
        {
            command.CommandText = @"UPDATE PatientDetails SET InsuranceNumber =
                COALESCE(NULLIF(InsuranceNumber, ''), NULLIF(PrivateInsurancePolicyNumber, ''))
                WHERE InsuranceNumber IS NULL OR InsuranceNumber = '';";
            command.ExecuteNonQuery();
        }
        command.CommandText = @"
            DROP INDEX IF EXISTS UX_PatientDetails_PrivatePolicy;
            CREATE UNIQUE INDEX IF NOT EXISTS UX_PatientDetails_RamqNumber
                ON PatientDetails (RamqNumber) WHERE RamqNumber IS NOT NULL;
            CREATE UNIQUE INDEX IF NOT EXISTS UX_PatientDetails_InsuranceNumber
                ON PatientDetails (InsuranceNumber) WHERE InsuranceNumber IS NOT NULL;";
        command.ExecuteNonQuery();
        transaction.Commit();
    }

}
