using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Data.Sqlite;

public sealed class AvailabilityGateway : GatewayBase
{
    public AvailabilityGateway(DatabaseConnection connection) : base(connection) { }

    public long Insert(long professionalId, DateTime start, DateTime end, int clinicLocationId,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "INSERT INTO Availabilities (ProfessionalId, Start, End, ClinicLocationId) VALUES ($professional, $start, $end, $clinic); SELECT last_insert_rowid();");
            cmd.Parameters.AddWithValue("$professional", professionalId);
            cmd.Parameters.AddWithValue("$start", Format(start)); cmd.Parameters.AddWithValue("$end", Format(end));
            cmd.Parameters.AddWithValue("$clinic", clinicLocationId);
            return (long)cmd.ExecuteScalar()!;
        });

    public AvailabilityRecord? SelectById(long id, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "SELECT Id, ProfessionalId, Start, End, ClinicLocationId FROM Availabilities WHERE Id=$id;");
            cmd.Parameters.AddWithValue("$id", id); using var r = cmd.ExecuteReader();
            return r.Read() ? Read(r) : null;
        });

    public IReadOnlyList<AvailabilityRecord> SelectByProfessional(long professionalId,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            var rows = new List<AvailabilityRecord>();
            using var cmd = CreateCommand(db, tx, "SELECT Id, ProfessionalId, Start, End, ClinicLocationId FROM Availabilities WHERE ProfessionalId=$professional ORDER BY Start;");
            cmd.Parameters.AddWithValue("$professional", professionalId); using var r = cmd.ExecuteReader();
            while (r.Read()) rows.Add(Read(r)); return rows;
        });

    public IReadOnlyList<AvailabilityRecord> SelectAll(SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            var rows = new List<AvailabilityRecord>();
            using var cmd = CreateCommand(db, tx, "SELECT Id, ProfessionalId, Start, End, ClinicLocationId FROM Availabilities ORDER BY Start;");
            using var r = cmd.ExecuteReader(); while (r.Read()) rows.Add(Read(r)); return rows;
        });

    public int Update(long id, long professionalId, DateTime start, DateTime end, int clinicLocationId,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "UPDATE Availabilities SET ProfessionalId=$professional, Start=$start, End=$end, ClinicLocationId=$clinic WHERE Id=$id;");
            cmd.Parameters.AddWithValue("$professional", professionalId);
            cmd.Parameters.AddWithValue("$start", Format(start)); cmd.Parameters.AddWithValue("$end", Format(end));
            cmd.Parameters.AddWithValue("$clinic", clinicLocationId);
            cmd.Parameters.AddWithValue("$id", id); return cmd.ExecuteNonQuery();
        });

    public int Delete(long id, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "DELETE FROM Availabilities WHERE Id=$id;");
            cmd.Parameters.AddWithValue("$id", id); return cmd.ExecuteNonQuery();
        });

    private static AvailabilityRecord Read(SqliteDataReader r) =>
        new(r.GetInt64(0), r.GetInt64(1), Parse(r.GetString(2)), Parse(r.GetString(3)), r.GetInt64(4));
    private static string Format(DateTime value) => value.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);
    private static DateTime Parse(string value) => DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
