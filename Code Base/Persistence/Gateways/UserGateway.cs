using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

public sealed class UserGateway : GatewayBase
{
    public UserGateway(DatabaseConnection databaseConnection) : base(databaseConnection) { }

    public UserAccount Create(string fullName, string username, string passwordHash,
        string passwordSalt, UserRole role, int? patientId, int? professionalId)
    {
        return WithConnection(null, null, (db, tx) =>
        {
            using var command = CreateCommand(db, tx, @"
                INSERT INTO Users (FullName, Username, PasswordHash, PasswordSalt, Role, PatientId, ProfessionalId)
                VALUES ($name, $username, $hash, $salt, $role, $patient, $professional);
                SELECT last_insert_rowid();");
            command.Parameters.AddWithValue("$name", fullName);
            command.Parameters.AddWithValue("$username", username);
            command.Parameters.AddWithValue("$hash", passwordHash);
            command.Parameters.AddWithValue("$salt", passwordSalt);
            command.Parameters.AddWithValue("$role", role.ToString());
            command.Parameters.AddWithValue("$patient", patientId is null ? DBNull.Value : patientId.Value);
            command.Parameters.AddWithValue("$professional", professionalId is null ? DBNull.Value : professionalId.Value);
            int id = checked((int)(long)command.ExecuteScalar()!);
            return new UserAccount(id, fullName, username, role, patientId, professionalId);
        });
    }

    public UserCredential? FindByUsername(string username)
    {
        return WithConnection(null, null, (db, tx) =>
        {
            using var command = CreateCommand(db, tx, @"
                SELECT Id, FullName, Username, PasswordHash, PasswordSalt, Role, PatientId, ProfessionalId
                FROM Users WHERE Username = $username COLLATE NOCASE;");
            command.Parameters.AddWithValue("$username", username);
            using var reader = command.ExecuteReader();
            if (!reader.Read()) return null;
            return new UserCredential(
                new UserAccount(reader.GetInt32(0), reader.GetString(1), reader.GetString(2),
                    Enum.Parse<UserRole>(reader.GetString(5)), reader.IsDBNull(6) ? null : reader.GetInt32(6),
                    reader.IsDBNull(7) ? null : reader.GetInt32(7)),
                reader.GetString(3), reader.GetString(4));
        });
    }

    public IReadOnlyList<UserAccount> FindAll()
    {
        return WithConnection(null, null, (db, tx) =>
        {
            var users = new List<UserAccount>();
            using var command = CreateCommand(db, tx,
                "SELECT Id, FullName, Username, Role, PatientId, ProfessionalId FROM Users ORDER BY Id;");
            using var reader = command.ExecuteReader();
            while (reader.Read())
                users.Add(new UserAccount(reader.GetInt32(0), reader.GetString(1), reader.GetString(2),
                    Enum.Parse<UserRole>(reader.GetString(3)), reader.IsDBNull(4) ? null : reader.GetInt32(4),
                    reader.IsDBNull(5) ? null : reader.GetInt32(5)));
            return users;
        });
    }

    public bool HasPatientAccount(int patientId)
    {
        return WithConnection(null, null, (db, tx) =>
        {
            using var command = CreateCommand(db, tx,
                "SELECT 1 FROM Users WHERE PatientId=$patient LIMIT 1;");
            command.Parameters.AddWithValue("$patient", patientId);
            return command.ExecuteScalar() is not null;
        });
    }
}
