using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

public sealed class ReferralGateway : GatewayBase
{
    public ReferralGateway(DatabaseConnection connection) : base(connection) { }

    public long Insert(int patientId, int? referringProfessionalId, string referringProfessionalName,
        string specialty, string reason, string priority, string status,
        int? requestedProfessionalId = null,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "INSERT INTO Referrals (PatientId, ReferringProfessionalId, ReferringProfessionalName, RequestedSpecialty, ClinicalReason, Priority, Status, RequestedProfessionalId) VALUES ($patient, $professional, $name, $specialty, $reason, $priority, $status, $target); SELECT last_insert_rowid();");
            cmd.Parameters.AddWithValue("$patient", patientId);
            cmd.Parameters.AddWithValue("$professional", (object?)referringProfessionalId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$name", referringProfessionalName);
            cmd.Parameters.AddWithValue("$specialty", (object?)specialty ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$reason", reason); cmd.Parameters.AddWithValue("$priority", priority);
            cmd.Parameters.AddWithValue("$status", status);
            cmd.Parameters.AddWithValue("$target", (object?)requestedProfessionalId ?? DBNull.Value);
            return (long)cmd.ExecuteScalar()!;
        });

    public IReadOnlyList<ReferralRecord> SelectByPatient(int patientId,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            var rows = new List<ReferralRecord>();
            using var cmd = CreateCommand(db, tx, "SELECT Id, PatientId, ReferringProfessionalId, ReferringProfessionalName, RequestedSpecialty, ClinicalReason, Priority, Status, RequestedProfessionalId FROM Referrals WHERE PatientId=$patient ORDER BY Id;");
            cmd.Parameters.AddWithValue("$patient", patientId);
            using var r = cmd.ExecuteReader();
            while (r.Read()) rows.Add(Read(r));
            return rows;
        });

    public ReferralRecord? SelectById(int id, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null) => WithConnection(connection, transaction, (db, tx) =>
    {
        using var cmd = CreateCommand(db, tx, "SELECT Id, PatientId, ReferringProfessionalId, ReferringProfessionalName, RequestedSpecialty, ClinicalReason, Priority, Status, RequestedProfessionalId FROM Referrals WHERE Id=$id;");
        cmd.Parameters.AddWithValue("$id", id); using var r = cmd.ExecuteReader();
        return r.Read() ? Read(r) : null;
    });

    public int UpdateStatus(int id, string status, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null) => WithConnection(connection, transaction, (db, tx) =>
    {
        using var cmd = CreateCommand(db, tx, "UPDATE Referrals SET Status=$status WHERE Id=$id;");
        cmd.Parameters.AddWithValue("$status", status); cmd.Parameters.AddWithValue("$id", id);
        return cmd.ExecuteNonQuery();
    });

    private static ReferralRecord Read(SqliteDataReader r) => new(r.GetInt64(0), r.GetInt64(1),
        r.IsDBNull(2) ? null : r.GetInt64(2), r.GetString(3), r.GetString(4),
        r.GetString(5), r.GetString(6), r.GetString(7), r.IsDBNull(8) ? null : r.GetInt64(8));
}
