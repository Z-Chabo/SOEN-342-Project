using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Data.Sqlite;

public sealed class AppointmentGateway : GatewayBase
{
    public AppointmentGateway(DatabaseConnection connection) : base(connection) { }

    public long Insert(long patientId, long professionalId, DateTime start, DateTime end,
        string? referralType, int? referralId, int status, bool arrived, DateTime? arrivalTime, int clinicLocationId,
        SqliteConnection? connection = null,
        SqliteTransaction? transaction = null, string? additionalNotes = null,
        string? observations = null, string? diagnosis = null,
        string? treatmentRecommendations = null, string? followUpRequirements = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "INSERT INTO Appointments (PatientId, ProfessionalId, Start, End, ReferralId, Status, Arrived, ArrivalTime, ClinicLocationId, AdditionalNotes, Observations, Diagnosis, TreatmentRecommendations, FollowUpRequirements) VALUES ($patient, $professional, $start, $end, $referralId, $status, $arrived, $arrivalTime, $clinic, $notes, $observations, $diagnosis, $treatment, $followUp); SELECT last_insert_rowid();");
            cmd.Parameters.AddWithValue("$patient", patientId); cmd.Parameters.AddWithValue("$professional", professionalId);
            cmd.Parameters.AddWithValue("$start", Format(start)); cmd.Parameters.AddWithValue("$end", Format(end));
            cmd.Parameters.AddWithValue("$referral", (object?)referralType ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$referralId", (object?)referralId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$notes", (object?)additionalNotes ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$observations", (object?)observations ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$diagnosis", (object?)diagnosis ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$treatment", (object?)treatmentRecommendations ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$followUp", (object?)followUpRequirements ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$status", status); cmd.Parameters.AddWithValue("$arrived", arrived ? 1 : 0); cmd.Parameters.AddWithValue("$arrivalTime", arrivalTime is DateTime at ? Format(at) : DBNull.Value);
            cmd.Parameters.AddWithValue("$clinic", clinicLocationId);
            return ExecuteBookingWrite(() => (long)cmd.ExecuteScalar()!);
        });

    public AppointmentRecord? SelectById(long id, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "SELECT Id, PatientId, ProfessionalId, Start, End, NULL AS ReferralType, ReferralId, Status, Arrived, ArrivalTime, ClinicLocationId, AdditionalNotes, Observations, Diagnosis, TreatmentRecommendations, FollowUpRequirements FROM Appointments WHERE Id=$id;");
            cmd.Parameters.AddWithValue("$id", id); using var r = cmd.ExecuteReader();
            return r.Read() ? Read(r) : null;
        });

    public IReadOnlyList<AppointmentRecord> SelectByPatient(long patientId,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            var rows = new List<AppointmentRecord>();
            using var cmd = CreateCommand(db, tx, "SELECT Id, PatientId, ProfessionalId, Start, End, NULL AS ReferralType, ReferralId, Status, Arrived, ArrivalTime, ClinicLocationId, AdditionalNotes, Observations, Diagnosis, TreatmentRecommendations, FollowUpRequirements FROM Appointments WHERE PatientId=$patient ORDER BY Start;");
            cmd.Parameters.AddWithValue("$patient", patientId); using var r = cmd.ExecuteReader();
            while (r.Read()) rows.Add(Read(r)); return rows;
        });

    public IReadOnlyList<AppointmentRecord> SelectByProfessional(long professionalId,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            var rows = new List<AppointmentRecord>();
            using var cmd = CreateCommand(db, tx, "SELECT Id, PatientId, ProfessionalId, Start, End, NULL AS ReferralType, ReferralId, Status, Arrived, ArrivalTime, ClinicLocationId, AdditionalNotes, Observations, Diagnosis, TreatmentRecommendations, FollowUpRequirements FROM Appointments WHERE ProfessionalId=$professional ORDER BY Start;");
            cmd.Parameters.AddWithValue("$professional", professionalId); using var r = cmd.ExecuteReader();
            while (r.Read()) rows.Add(Read(r)); return rows;
        });

    public IReadOnlyList<AppointmentRecord> SelectAll(SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            var rows = new List<AppointmentRecord>();
            using var cmd = CreateCommand(db, tx, "SELECT Id, PatientId, ProfessionalId, Start, End, NULL AS ReferralType, ReferralId, Status, Arrived, ArrivalTime, ClinicLocationId, AdditionalNotes, Observations, Diagnosis, TreatmentRecommendations, FollowUpRequirements FROM Appointments ORDER BY Start;");
            using var r = cmd.ExecuteReader(); while (r.Read()) rows.Add(Read(r)); return rows;
        });

    public int Update(long id, long patientId, long professionalId, DateTime start,
        DateTime end, string? referralType, int? referralId, int status, bool arrived, DateTime? arrivalTime, int clinicLocationId,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null, string? additionalNotes = null,
        string? observations = null, string? diagnosis = null,
        string? treatmentRecommendations = null, string? followUpRequirements = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "UPDATE Appointments SET PatientId=$patient, ProfessionalId=$professional, Start=$start, End=$end, ReferralId=$referralId, Status=$status, Arrived=$arrived, ArrivalTime=$arrivalTime, ClinicLocationId=$clinic, AdditionalNotes=$notes, Observations=$observations, Diagnosis=$diagnosis, TreatmentRecommendations=$treatment, FollowUpRequirements=$followUp WHERE Id=$id;");
            cmd.Parameters.AddWithValue("$patient", patientId); cmd.Parameters.AddWithValue("$professional", professionalId);
            cmd.Parameters.AddWithValue("$start", Format(start)); cmd.Parameters.AddWithValue("$end", Format(end));
            cmd.Parameters.AddWithValue("$referral", (object?)referralType ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$referralId", (object?)referralId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$notes", (object?)additionalNotes ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$observations", (object?)observations ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$diagnosis", (object?)diagnosis ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$treatment", (object?)treatmentRecommendations ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$followUp", (object?)followUpRequirements ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$status", status); cmd.Parameters.AddWithValue("$arrived", arrived ? 1 : 0); cmd.Parameters.AddWithValue("$arrivalTime", arrivalTime is DateTime at ? Format(at) : DBNull.Value);
            cmd.Parameters.AddWithValue("$clinic", clinicLocationId);
            cmd.Parameters.AddWithValue("$id", id); return ExecuteBookingWrite(cmd.ExecuteNonQuery);
        });

    public int Delete(long id, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "DELETE FROM Appointments WHERE Id=$id;");
            cmd.Parameters.AddWithValue("$id", id); return cmd.ExecuteNonQuery();
        });

    private static T ExecuteBookingWrite<T>(Func<T> write)
    {
        try { return write(); }
        catch (SqliteException error) when (error.SqliteErrorCode == 19 &&
            error.Message.Contains("Booked appointments cannot overlap for the same professional or patient.", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The patient or professional already has an appointment at this time. Choose another time.", error);
        }
    }

    private static AppointmentRecord Read(SqliteDataReader r) =>
        new(r.GetInt64(0), r.GetInt64(1), r.GetInt64(2), Parse(r.GetString(3)), Parse(r.GetString(4)),
            r.IsDBNull(5) ? null : r.GetString(5), r.IsDBNull(6) ? null : r.GetInt64(6), r.GetInt32(7), r.GetInt32(8) != 0,
            r.IsDBNull(9) ? null : Parse(r.GetString(9)), r.GetInt64(10),
            r.IsDBNull(11) ? null : r.GetString(11), r.IsDBNull(12) ? null : r.GetString(12),
            r.IsDBNull(13) ? null : r.GetString(13), r.IsDBNull(14) ? null : r.GetString(14),
            r.IsDBNull(15) ? null : r.GetString(15));
    private static string Format(DateTime value) => value.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);
    private static DateTime Parse(string value) => DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
