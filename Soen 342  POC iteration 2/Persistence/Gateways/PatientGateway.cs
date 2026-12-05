using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Data.Sqlite;

public sealed class PatientGateway : GatewayBase
{
    public PatientGateway(DatabaseConnection connection) : base(connection) { }

    // Retained for legacy callers that only have a display name. New patient
    // registration should use Insert(Patient), which stores all patient data.
    public long Insert(string name, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            string[] parts = (name ?? string.Empty).Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            string firstName = parts.Length > 0 ? parts[0] : "Unknown";
            string lastName = parts.Length > 1 ? parts[1] : "Unknown";
            using var cmd = CreateCommand(db, tx, @"INSERT INTO Patients
                (FirstName, LastName, DateOfBirth, PhoneNumber, InsuranceNumber) VALUES ($first, $last, '1900-01-01', 'Unknown', NULL);
                SELECT last_insert_rowid();");
            cmd.Parameters.AddWithValue("$first", firstName);
            cmd.Parameters.AddWithValue("$last", lastName);
            return (long)cmd.ExecuteScalar()!;
        });

    public long Insert(Patient patient, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, @"INSERT INTO Patients
                (FirstName, LastName, DateOfBirth, PhoneNumber, RamqNumber, InsuranceNumber)
                VALUES ($first, $last, $dob, $phone, $ramq, $insurance);
                SELECT last_insert_rowid();");
            AddPatientParameters(cmd, patient);
            return (long)cmd.ExecuteScalar()!;
        });

    public PatientRecord? SelectById(long id, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, @"SELECT Id, FirstName, LastName,
                DateOfBirth, PhoneNumber, RamqNumber, InsuranceNumber
                FROM Patients WHERE Id = $id;");
            cmd.Parameters.AddWithValue("$id", id);
            using var reader = cmd.ExecuteReader();
            return reader.Read() ? ReadPatient(reader) : null;
        });

    public IReadOnlyList<PatientRecord> SelectAll(SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            var rows = new List<PatientRecord>();
            using var cmd = CreateCommand(db, tx, @"SELECT Id, FirstName, LastName,
                DateOfBirth, PhoneNumber, RamqNumber, InsuranceNumber
                FROM Patients ORDER BY Id;");
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) rows.Add(ReadPatient(reader));
            return rows;
        });

    public int Update(long id, string name, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            string[] parts = (name ?? string.Empty).Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return 0;
            using var cmd = CreateCommand(db, tx, @"UPDATE Patients SET FirstName=$first, LastName=$last WHERE Id=$id;");
            cmd.Parameters.AddWithValue("$first", parts[0]);
            cmd.Parameters.AddWithValue("$last", parts.Length > 1 ? parts[1] : "Unknown");
            cmd.Parameters.AddWithValue("$id", id);
            return cmd.ExecuteNonQuery();
        });

    public int Update(long id, Patient patient, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, @"UPDATE Patients SET FirstName=$first,
                LastName=$last, DateOfBirth=$dob, PhoneNumber=$phone,
                RamqNumber=$ramq, InsuranceNumber=$insurance WHERE Id=$id;");
            AddPatientParameters(cmd, patient);
            cmd.Parameters.AddWithValue("$id", id);
            return cmd.ExecuteNonQuery();
        });

    public int Delete(long id, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "DELETE FROM Patients WHERE Id = $id;");
            cmd.Parameters.AddWithValue("$id", id); return cmd.ExecuteNonQuery();
        });

    private static void AddPatientParameters(SqliteCommand command, Patient patient)
    {
        command.Parameters.AddWithValue("$first", patient.FirstName);
        command.Parameters.AddWithValue("$last", patient.LastName);
        command.Parameters.AddWithValue("$dob", patient.DateOfBirth!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$phone", patient.PhoneNumber);
        command.Parameters.AddWithValue("$ramq", (object?)patient.RamqNumber ?? DBNull.Value);
        command.Parameters.AddWithValue("$insurance", (object?)patient.InsuranceNumber ?? DBNull.Value);
    }

    private static PatientRecord ReadPatient(SqliteDataReader reader) => new(
        reader.GetInt64(0), $"{reader.GetString(1)} {reader.GetString(2)}".Trim(),
        reader.GetString(1), reader.GetString(2),
        DateTime.Parse(reader.GetString(3), CultureInfo.InvariantCulture), reader.GetString(4),
        reader.IsDBNull(5) ? null : reader.GetString(5),
        reader.IsDBNull(6) ? null : reader.GetInt32(6));
}
