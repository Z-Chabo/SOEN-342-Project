using System.Collections.Generic;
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

    public PatientRecord? SelectById(long id, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "SELECT Id, Name FROM Patients WHERE Id = $id;");
            cmd.Parameters.AddWithValue("$id", id);
            using var reader = cmd.ExecuteReader();
            return reader.Read() ? new PatientRecord(reader.GetInt64(0), reader.GetString(1)) : null;
        });

    public IReadOnlyList<PatientRecord> SelectAll(SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            var rows = new List<PatientRecord>();
            using var cmd = CreateCommand(db, tx, "SELECT Id, Name FROM Patients ORDER BY Id;");
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) rows.Add(new PatientRecord(reader.GetInt64(0), reader.GetString(1)));
            return rows;
        });

    public int Update(long id, string name, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "UPDATE Patients SET Name = $name WHERE Id = $id;");
            cmd.Parameters.AddWithValue("$name", name); cmd.Parameters.AddWithValue("$id", id);
            return cmd.ExecuteNonQuery();
        });

    public int Delete(long id, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "DELETE FROM Patients WHERE Id = $id;");
            cmd.Parameters.AddWithValue("$id", id); return cmd.ExecuteNonQuery();
        });
}
