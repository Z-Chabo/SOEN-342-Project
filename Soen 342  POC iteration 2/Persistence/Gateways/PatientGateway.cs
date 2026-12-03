using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Data.Sqlite;

public sealed class PatientGateway : GatewayBase
{
    public PatientGateway(DatabaseConnection connection) : base(connection) { }

    public long Insert(string name, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "INSERT INTO Patients (Name) VALUES ($name); SELECT last_insert_rowid();");
            cmd.Parameters.AddWithValue("$name", name);
            return (long)cmd.ExecuteScalar()!;
        });

    public long Insert(Patient patient, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using SqliteTransaction? localTransaction = tx is null ? db.BeginTransaction() : null;
            SqliteTransaction? activeTransaction = tx ?? localTransaction;
            using var patientCommand = CreateCommand(db, activeTransaction,
                "INSERT INTO Patients (Name) VALUES ($name); SELECT last_insert_rowid();");
            patientCommand.Parameters.AddWithValue("$name", patient.Name);
            long id = (long)patientCommand.ExecuteScalar()!;
            InsertDetails(db, activeTransaction, id, patient);
            localTransaction?.Commit();
            return id;
        });

    public PatientRecord? SelectById(long id, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, @"SELECT p.Id, p.Name, d.FirstName, d.LastName,
                d.DateOfBirth, d.PhoneNumber, d.RamqNumber, d.InsuranceNumber FROM Patients p
                LEFT JOIN PatientDetails d ON d.PatientId = p.Id WHERE p.Id = $id;");
            cmd.Parameters.AddWithValue("$id", id);
            using var reader = cmd.ExecuteReader();
            return reader.Read() ? ReadPatient(reader) : null;
        });

    public IReadOnlyList<PatientRecord> SelectAll(SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            var rows = new List<PatientRecord>();
            using var cmd = CreateCommand(db, tx, @"SELECT p.Id, p.Name, d.FirstName, d.LastName,
                d.DateOfBirth, d.PhoneNumber, d.RamqNumber, d.InsuranceNumber FROM Patients p
                LEFT JOIN PatientDetails d ON d.PatientId = p.Id ORDER BY p.Id;");
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) rows.Add(ReadPatient(reader));
            return rows;
        });

    public int Update(long id, string name, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "UPDATE Patients SET Name = $name WHERE Id = $id;");
            cmd.Parameters.AddWithValue("$name", name); cmd.Parameters.AddWithValue("$id", id);
            return cmd.ExecuteNonQuery();
        });

    public int Update(long id, Patient patient, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using SqliteTransaction? localTransaction = tx is null ? db.BeginTransaction() : null;
            SqliteTransaction? activeTransaction = tx ?? localTransaction;
            using var command = CreateCommand(db, activeTransaction,
                "UPDATE Patients SET Name=$name WHERE Id=$id;");
            command.Parameters.AddWithValue("$name", patient.Name);
            command.Parameters.AddWithValue("$id", id);
            int changed = command.ExecuteNonQuery();
            if (changed == 0) return 0;
            using var detailsCommand = CreateCommand(db, activeTransaction, @"
                INSERT INTO PatientDetails (PatientId, FirstName, LastName, DateOfBirth, PhoneNumber,
                    RamqNumber, InsuranceNumber)
                VALUES ($id, $first, $last, $dob, $phone, $ramq, $insurance)
                ON CONFLICT(PatientId) DO UPDATE SET FirstName=excluded.FirstName,
                    LastName=excluded.LastName, DateOfBirth=excluded.DateOfBirth,
                    PhoneNumber=excluded.PhoneNumber, RamqNumber=excluded.RamqNumber,
                    InsuranceNumber=excluded.InsuranceNumber;");
            AddDetailsParameters(detailsCommand, id, patient);
            detailsCommand.ExecuteNonQuery();
            localTransaction?.Commit();
            return changed;
        });

    public int Delete(long id, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "DELETE FROM Patients WHERE Id = $id;");
            cmd.Parameters.AddWithValue("$id", id); return cmd.ExecuteNonQuery();
        });

    private static void InsertDetails(SqliteConnection db, SqliteTransaction? tx, long id, Patient patient)
    {
        using var command = CreateCommand(db, tx, @"
            INSERT INTO PatientDetails (PatientId, FirstName, LastName, DateOfBirth, PhoneNumber,
                RamqNumber, InsuranceNumber)
            VALUES ($id, $first, $last, $dob, $phone, $ramq, $insurance);");
        AddDetailsParameters(command, id, patient);
        command.ExecuteNonQuery();
    }

    private static void AddDetailsParameters(SqliteCommand command, long id, Patient patient)
    {
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$first", patient.FirstName);
        command.Parameters.AddWithValue("$last", patient.LastName);
        command.Parameters.AddWithValue("$dob", patient.DateOfBirth!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$phone", patient.PhoneNumber);
        command.Parameters.AddWithValue("$ramq", (object?)patient.RamqNumber ?? DBNull.Value);
        command.Parameters.AddWithValue("$insurance", (object?)patient.InsuranceNumber ?? DBNull.Value);
    }

    private static PatientRecord ReadPatient(SqliteDataReader reader) => new(
        reader.GetInt64(0), reader.GetString(1),
        reader.IsDBNull(2) ? null : reader.GetString(2),
        reader.IsDBNull(3) ? null : reader.GetString(3),
        reader.IsDBNull(4) ? null : DateTime.Parse(reader.GetString(4), CultureInfo.InvariantCulture),
        reader.IsDBNull(5) ? null : reader.GetString(5),
        reader.IsDBNull(6) ? null : reader.GetString(6),
        reader.IsDBNull(7) ? null : reader.GetString(7));
}
