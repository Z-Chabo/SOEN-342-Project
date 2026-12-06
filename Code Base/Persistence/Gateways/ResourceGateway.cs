using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

public sealed class ResourceGateway : GatewayBase
{
    public ResourceGateway(DatabaseConnection database) : base(database) { }

    public T InTransaction<T>(Func<SqliteConnection, SqliteTransaction, T> action)
    {
        using var connection = DatabaseConnection.CreateConnection();
        using var transaction = connection.BeginTransaction();
        T result = action(connection, transaction);
        transaction.Commit();
        return result;
    }

    public Resource Insert(string name, ResourceType type, int clinicId) => WithConnection(null, null, (db, tx) =>
    {
        using var cmd = CreateCommand(db, tx, "INSERT INTO Resources(Name,Type,ClinicLocationId) VALUES($name,$type,$clinic); SELECT last_insert_rowid();");
        cmd.Parameters.AddWithValue("$name", name); cmd.Parameters.AddWithValue("$type", type.ToString());
        cmd.Parameters.AddWithValue("$clinic", clinicId);
        return new Resource(checked((int)(long)cmd.ExecuteScalar()!), name, type, clinicId);
    });

    public List<Resource> Select(int clinicId, int? appointmentId = null,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) => WithConnection(connection, transaction, (db, tx) =>
    {
        using var cmd = CreateCommand(db, tx, "SELECT ResourceId,Name,Type,ClinicLocationId FROM Resources WHERE ClinicLocationId=$clinic AND ($appointment IS NULL OR ResourceId IN (SELECT ResourceId FROM AppointmentResource WHERE AppointmentId=$appointment)) ORDER BY ResourceId;");
        cmd.Parameters.AddWithValue("$clinic", clinicId); cmd.Parameters.AddWithValue("$appointment", (object?)appointmentId ?? DBNull.Value);
        using var reader = cmd.ExecuteReader(); var result = new List<Resource>();
        while (reader.Read()) result.Add(new Resource(reader.GetInt32(0), reader.GetString(1), Enum.Parse<ResourceType>(reader.GetString(2)), reader.GetInt32(3)));
        return result;
    });

    public bool IsFree(int resourceId, DateTime start, DateTime end, int? ignoredAppointment = null,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) => WithConnection(connection, transaction, (db, tx) =>
    {
        using var cmd = CreateCommand(db, tx, "SELECT COUNT(*) FROM AppointmentResource ar JOIN Appointments a ON a.Id=ar.AppointmentId WHERE ar.ResourceId=$resource AND a.Status<>1 AND ($ignore IS NULL OR a.Id<>$ignore) AND julianday($start)<julianday(a.End) AND julianday($end)>julianday(a.Start);");
        cmd.Parameters.AddWithValue("$resource", resourceId); cmd.Parameters.AddWithValue("$ignore", (object?)ignoredAppointment ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$start", start.ToString("yyyy-MM-ddTHH:mm:ss")); cmd.Parameters.AddWithValue("$end", end.ToString("yyyy-MM-ddTHH:mm:ss"));
        return (long)cmd.ExecuteScalar()! == 0;
    });

    public List<Resource> SelectManual(int appointmentId, SqliteConnection db, SqliteTransaction tx)
    {
        using var cmd = CreateCommand(db, tx, "SELECT r.ResourceId,r.Name,r.Type,r.ClinicLocationId FROM AppointmentResource ar JOIN Resources r ON r.ResourceId=ar.ResourceId WHERE ar.AppointmentId=$appointment AND ar.IsAutomatic=0 ORDER BY r.ResourceId;");
        cmd.Parameters.AddWithValue("$appointment", appointmentId);
        using var reader = cmd.ExecuteReader();
        var result = new List<Resource>();
        while (reader.Read()) result.Add(new Resource(reader.GetInt32(0), reader.GetString(1), Enum.Parse<ResourceType>(reader.GetString(2)), reader.GetInt32(3)));
        return result;
    }

    public bool Allocate(int appointmentId, int resourceId, SqliteConnection db, SqliteTransaction tx, bool automatic = false)
    {
        using var cmd = CreateCommand(db, tx, "INSERT OR IGNORE INTO AppointmentResource(AppointmentId,ResourceId,IsAutomatic) VALUES($appointment,$resource,$automatic);");
        cmd.Parameters.AddWithValue("$appointment", appointmentId); cmd.Parameters.AddWithValue("$resource", resourceId);
        cmd.Parameters.AddWithValue("$automatic", automatic ? 1 : 0); return cmd.ExecuteNonQuery() > 0;
    }

    public int Remove(int appointmentId, int resourceId) => WithConnection(null, null, (db, tx) =>
    {
        using var cmd = CreateCommand(db, tx, "DELETE FROM AppointmentResource WHERE AppointmentId=$appointment AND ResourceId=$resource;");
        cmd.Parameters.AddWithValue("$appointment", appointmentId); cmd.Parameters.AddWithValue("$resource", resourceId); return cmd.ExecuteNonQuery();
    });
}
