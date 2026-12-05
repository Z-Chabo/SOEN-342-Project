using System;
using System.Globalization;
using System.Threading;
using Microsoft.Data.Sqlite;

public sealed class AuditService
{
    private static readonly AsyncLocal<int?> currentUserId = new();
    private static AuditService? active;
    private readonly DatabaseConnection database;

    public AuditService(DatabaseConnection database) => this.database = database;

    public void Activate() => active = this;
    public static void SetCurrentUser(int? userId) => currentUserId.Value = userId;
    public static int? CurrentUserId => currentUserId.Value;

    public static void Record(string action, int entityId)
    {
        if (active is not null && currentUserId.Value is int userId)
            active.Write(userId, action, entityId);
    }

    public static void RecordForUser(int userId, string action, int entityId) =>
        active?.Write(userId, action, entityId);

    private void Write(int userId, string action, int entityId)
    {
        if (userId <= 0 || entityId <= 0) throw new ArgumentOutOfRangeException(nameof(userId));
        using SqliteConnection connection = database.CreateConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT INTO AuditLogs(UserId,Action,Timestamp) VALUES($user,$action,$time);";
        command.Parameters.AddWithValue("$user", userId);
        command.Parameters.AddWithValue("$action", $"{action} {entityId}");
        command.Parameters.AddWithValue("$time", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();
    }
}
