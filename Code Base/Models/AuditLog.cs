using System;

public sealed record AuditLog(long AuditLogId, int UserId, string Action, DateTime Timestamp);
