using System.Collections.Generic;
using Microsoft.Data.Sqlite;

public sealed class MedicalProfessionalGateway : GatewayBase
{
    public MedicalProfessionalGateway(DatabaseConnection connection) : base(connection) { }

    public long Insert(string firstName, string lastName, string title, string specialty,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "INSERT INTO MedicalProfessionals (FirstName, LastName, Title, Specialty) VALUES ($first, $last, $title, $specialty); SELECT last_insert_rowid();");
            cmd.Parameters.AddWithValue("$first", firstName); cmd.Parameters.AddWithValue("$last", lastName);
            cmd.Parameters.AddWithValue("$title", title); cmd.Parameters.AddWithValue("$specialty", specialty);
            return (long)cmd.ExecuteScalar()!;
        });

    public long InsertWithId(long id, string firstName, string lastName, string title, string specialty,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "INSERT INTO MedicalProfessionals (Id, FirstName, LastName, Title, Specialty) VALUES ($id, $first, $last, $title, $specialty);");
            cmd.Parameters.AddWithValue("$id", id); cmd.Parameters.AddWithValue("$first", firstName);
            cmd.Parameters.AddWithValue("$last", lastName); cmd.Parameters.AddWithValue("$title", title);
            cmd.Parameters.AddWithValue("$specialty", specialty); cmd.ExecuteNonQuery();
            return id;
        });

    public MedicalProfessionalRecord? SelectById(long id, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "SELECT Id, FirstName, LastName, Title, Specialty FROM MedicalProfessionals WHERE Id = $id;");
            cmd.Parameters.AddWithValue("$id", id); using var r = cmd.ExecuteReader();
            return r.Read() ? Read(r) : null;
        });

    public IReadOnlyList<MedicalProfessionalRecord> SelectAll(SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            var rows = new List<MedicalProfessionalRecord>();
            using var cmd = CreateCommand(db, tx, "SELECT Id, FirstName, LastName, Title, Specialty FROM MedicalProfessionals ORDER BY Id;");
            using var r = cmd.ExecuteReader(); while (r.Read()) rows.Add(Read(r)); return rows;
        });

    public int Update(long id, string firstName, string lastName, string title, string specialty,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "UPDATE MedicalProfessionals SET FirstName=$first, LastName=$last, Title=$title, Specialty=$specialty WHERE Id=$id;");
            cmd.Parameters.AddWithValue("$first", firstName); cmd.Parameters.AddWithValue("$last", lastName);
            cmd.Parameters.AddWithValue("$title", title); cmd.Parameters.AddWithValue("$specialty", specialty);
            cmd.Parameters.AddWithValue("$id", id); return cmd.ExecuteNonQuery();
        });

    public int Delete(long id, SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        WithConnection(connection, transaction, (db, tx) =>
        {
            using var cmd = CreateCommand(db, tx, "DELETE FROM MedicalProfessionals WHERE Id=$id;");
            cmd.Parameters.AddWithValue("$id", id); return cmd.ExecuteNonQuery();
        });

    private static MedicalProfessionalRecord Read(SqliteDataReader r) =>
        new(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4));
}
