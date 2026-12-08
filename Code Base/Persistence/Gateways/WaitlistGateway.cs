using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Data.Sqlite;

public sealed record WaitlistRecord(long Id, long PatientId, string RequestType,
    long? ProfessionalId, string? Specialty, DateTime? StartDate,
    DateTime? EndDate, int QueuePosition);

public sealed class WaitlistGateway : GatewayBase
{
    public WaitlistGateway(DatabaseConnection connection) : base(connection) { }

    public long Insert(WaitlistEntry entry) => WithConnection(null, null, (db, tx) =>
    {
        using var cmd = CreateCommand(db, tx, @"INSERT INTO WaitlistEntries
            (PatientId, RequestType, ProfessionalId, Specialty, StartDate, EndDate, QueuePosition)
            VALUES ($patient, $type, $professional, $specialty, $start, $end, $position);
            SELECT last_insert_rowid();");
        BindEntry(cmd, entry);
        return (long)cmd.ExecuteScalar()!;
    });

    public IReadOnlyList<WaitlistRecord> SelectAll() => WithConnection(null, null, (db, tx) =>
    {
        var entries = new List<WaitlistRecord>();
        using var cmd = CreateCommand(db, tx, @"SELECT Id, PatientId, RequestType, ProfessionalId,
            Specialty, StartDate, EndDate, QueuePosition FROM WaitlistEntries ORDER BY QueuePosition, Id;");
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            entries.Add(new WaitlistRecord(reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetInt64(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : Parse(reader.GetString(5)),
                reader.IsDBNull(6) ? null : Parse(reader.GetString(6)), reader.GetInt32(7)));
        return entries;
    });

    public void SaveOrder(IReadOnlyList<int> orderedEntryIds, int? removedEntryId = null)
    {
        try
        {
            using var connection = DatabaseConnection.CreateConnection();
            using var transaction = connection.BeginTransaction();
            if (removedEntryId is int removedId) Delete(removedId, connection, transaction);
            for (int index = 0; index < orderedEntryIds.Count; index++)
                UpdatePosition(orderedEntryIds[index], index + 1, connection, transaction);
            transaction.Commit();
        }
        catch (SqliteException error)
        {
            throw new InvalidOperationException(
                "Could not update the waitlist. The original queue has been kept. Please try again.", error);
        }
    }

    public void UpdatePosition(int id, int position, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null) => WithConnection(connection, transaction, (db, tx) =>
    {
        using var cmd = CreateCommand(db, tx,
            "UPDATE WaitlistEntries SET QueuePosition=$position WHERE Id=$id;");
        cmd.Parameters.AddWithValue("$position", position);
        cmd.Parameters.AddWithValue("$id", id);
        if (cmd.ExecuteNonQuery() == 0) throw new InvalidOperationException($"Waitlist entry {id} was not found.");
        return 0;
    });

    public void Delete(int id, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null) => WithConnection(connection, transaction, (db, tx) =>
    {
        using var cmd = CreateCommand(db, tx, "DELETE FROM WaitlistEntries WHERE Id=$id;");
        cmd.Parameters.AddWithValue("$id", id);
        if (cmd.ExecuteNonQuery() == 0) throw new InvalidOperationException($"Waitlist entry {id} was not found.");
        return 0;
    });

    private static void BindEntry(SqliteCommand cmd, WaitlistEntry entry)
    {
        cmd.Parameters.AddWithValue("$patient", entry.Patient.Id);
        cmd.Parameters.AddWithValue("$type", entry.RequestType.ToString());
        cmd.Parameters.AddWithValue("$professional", (object?)entry.ProfessionalId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$specialty", (object?)entry.Specialty ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$start", (object?)Format(entry.StartDate) ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$end", (object?)Format(entry.EndDate) ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$position", entry.QueuePosition);
    }

    private static string? Format(DateTime? value) => value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static DateTime Parse(string value) => DateTime.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
