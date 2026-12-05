using System.Collections.Generic;
using Microsoft.Data.Sqlite;

public sealed class ClinicLocationGateway : GatewayBase
{
    public ClinicLocationGateway(DatabaseConnection connection) : base(connection) { }

    public long InsertOrGet(string name, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx,
                "INSERT OR IGNORE INTO ClinicLocations (Name) VALUES ($name);");
            cmd.Parameters.AddWithValue("$name", name);
            cmd.ExecuteNonQuery();
            using var select = CreateCommand(db, tx,
                "SELECT Id FROM ClinicLocations WHERE Name=$name COLLATE NOCASE;");
            select.Parameters.AddWithValue("$name", name);
            return (long)select.ExecuteScalar()!;
        });

    public ClinicLocationRecord? SelectById(long id, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "SELECT Id, Name FROM ClinicLocations WHERE Id=$id;");
            cmd.Parameters.AddWithValue("$id", id);
            using var reader = cmd.ExecuteReader();
            return reader.Read() ? new ClinicLocationRecord(reader.GetInt64(0), reader.GetString(1)) : null;
        });

    public IReadOnlyList<ClinicLocationRecord> SelectAll(SqliteConnection? connection = null,
        SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            var rows = new List<ClinicLocationRecord>();
            using var cmd = CreateCommand(db, tx, "SELECT Id, Name FROM ClinicLocations ORDER BY Name COLLATE NOCASE;");
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) rows.Add(new ClinicLocationRecord(reader.GetInt64(0), reader.GetString(1)));
            return rows;
        });

    public void AssociateProfessional(long professionalId, long clinicLocationId,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx,
                "INSERT OR IGNORE INTO ProfessionalClinicLocation (ProfessionalId, ClinicLocationId) VALUES ($professional, $clinic);");
            cmd.Parameters.AddWithValue("$professional", professionalId);
            cmd.Parameters.AddWithValue("$clinic", clinicLocationId);
            cmd.ExecuteNonQuery();
            return 0;
        });

    public IReadOnlyList<ProfessionalClinicLocationRecord> SelectAssociations(
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            var rows = new List<ProfessionalClinicLocationRecord>();
            using var cmd = CreateCommand(db, tx,
                "SELECT ProfessionalId, ClinicLocationId FROM ProfessionalClinicLocation ORDER BY ProfessionalId, ClinicLocationId;");
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) rows.Add(new ProfessionalClinicLocationRecord(reader.GetInt64(0), reader.GetInt64(1)));
            return rows;
        });
}
