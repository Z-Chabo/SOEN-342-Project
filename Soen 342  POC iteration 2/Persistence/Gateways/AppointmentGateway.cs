using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Data.Sqlite;

public sealed class AppointmentGateway : GatewayBase
{
    public AppointmentGateway(DatabaseConnection connection) : base(connection) { }

    public long Insert(long patientId, long professionalId, DateTime start, DateTime end,
        string? referralType, int status, int method, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null, string? additionalNotes = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "INSERT INTO Appointments (PatientId, ProfessionalId, Start, End, ReferralType, Status, Method, AdditionalNotes) VALUES ($patient, $professional, $start, $end, $referral, $status, $method, $notes); SELECT last_insert_rowid();");
            cmd.Parameters.AddWithValue("$patient", patientId); cmd.Parameters.AddWithValue("$professional", professionalId);
            cmd.Parameters.AddWithValue("$start", Format(start)); cmd.Parameters.AddWithValue("$end", Format(end));
            cmd.Parameters.AddWithValue("$referral", (object?)referralType ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$notes", (object?)additionalNotes ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$status", status); cmd.Parameters.AddWithValue("$method", method);
            return (long)cmd.ExecuteScalar()!;
        });

    public AppointmentRecord? SelectById(long id, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "SELECT Id, PatientId, ProfessionalId, Start, End, ReferralType, Status, Method, AdditionalNotes FROM Appointments WHERE Id=$id;");
            cmd.Parameters.AddWithValue("$id", id); using var r = cmd.ExecuteReader();
            return r.Read() ? Read(r) : null;
        });

    public IReadOnlyList<AppointmentRecord> SelectByPatient(long patientId,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            var rows = new List<AppointmentRecord>();
            using var cmd = CreateCommand(db, tx, "SELECT Id, PatientId, ProfessionalId, Start, End, ReferralType, Status, Method, AdditionalNotes FROM Appointments WHERE PatientId=$patient ORDER BY Start;");
            cmd.Parameters.AddWithValue("$patient", patientId); using var r = cmd.ExecuteReader();
            while (r.Read()) rows.Add(Read(r)); return rows;
        });

    public IReadOnlyList<AppointmentRecord> SelectByProfessional(long professionalId,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            var rows = new List<AppointmentRecord>();
            using var cmd = CreateCommand(db, tx, "SELECT Id, PatientId, ProfessionalId, Start, End, ReferralType, Status, Method, AdditionalNotes FROM Appointments WHERE ProfessionalId=$professional ORDER BY Start;");
            cmd.Parameters.AddWithValue("$professional", professionalId); using var r = cmd.ExecuteReader();
            while (r.Read()) rows.Add(Read(r)); return rows;
        });

    public IReadOnlyList<AppointmentRecord> SelectAll(SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            var rows = new List<AppointmentRecord>();
            using var cmd = CreateCommand(db, tx, "SELECT Id, PatientId, ProfessionalId, Start, End, ReferralType, Status, Method, AdditionalNotes FROM Appointments ORDER BY Start;");
            using var r = cmd.ExecuteReader(); while (r.Read()) rows.Add(Read(r)); return rows;
        });

    public int Update(long id, long patientId, long professionalId, DateTime start,
        DateTime end, string? referralType, int status, int method,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null, string? additionalNotes = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "UPDATE Appointments SET PatientId=$patient, ProfessionalId=$professional, Start=$start, End=$end, ReferralType=$referral, Status=$status, Method=$method, AdditionalNotes=$notes WHERE Id=$id;");
            cmd.Parameters.AddWithValue("$patient", patientId); cmd.Parameters.AddWithValue("$professional", professionalId);
            cmd.Parameters.AddWithValue("$start", Format(start)); cmd.Parameters.AddWithValue("$end", Format(end));
            cmd.Parameters.AddWithValue("$referral", (object?)referralType ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$notes", (object?)additionalNotes ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$status", status); cmd.Parameters.AddWithValue("$method", method);
            cmd.Parameters.AddWithValue("$id", id); return cmd.ExecuteNonQuery();
        });

    public int Delete(long id, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "DELETE FROM Appointments WHERE Id=$id;");
            cmd.Parameters.AddWithValue("$id", id); return cmd.ExecuteNonQuery();
        });

    private static AppointmentRecord Read(SqliteDataReader r) =>
        new(r.GetInt64(0), r.GetInt64(1), r.GetInt64(2), Parse(r.GetString(3)), Parse(r.GetString(4)),
            r.IsDBNull(5) ? null : r.GetString(5), r.GetInt32(6), r.GetInt32(7), r.IsDBNull(8) ? null : r.GetString(8));
    private static string Format(DateTime value) => value.ToString("O", CultureInfo.InvariantCulture);
    private static DateTime Parse(string value) => DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
