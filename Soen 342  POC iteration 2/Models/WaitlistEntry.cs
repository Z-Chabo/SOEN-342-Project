using System;

public enum WaitlistRequestType
{
    Professional,
    Specialty,
    DateRange
}

public sealed class WaitlistEntry
{
    public int Id { get; internal set; }
    public Patient Patient { get; init; } = null!;
    public WaitlistRequestType RequestType { get; init; }
    public int? ProfessionalId { get; init; }
    public string? Specialty { get; init; }
    public DateTime? StartDate { get; init; }
    public DateTime? EndDate { get; init; }
    public int QueuePosition { get; internal set; }
}
