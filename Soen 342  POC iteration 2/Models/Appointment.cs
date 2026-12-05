using System;

public class Appointment
{
    public int Id { get; init; }
    public Patient Patient { get; init; } = null!;
    public int ProfessionalId { get; init; }
    public int ClinicLocationId { get; init; }
    public DateTime DateTime { get; init; }
    public DateTime End { get; init; }
    public string? ReferralType { get; init; }
    public int? ReferralId { get; init; }
    public AppointmentStatus Status { get; internal set; } = AppointmentStatus.Booked;
    public bool Arrived { get; internal set; }
    public DateTime? ArrivalTime { get; internal set; }
    public string CalendarUid { get; init; } = Guid.NewGuid().ToString("N") + "@ats";
    public string? AdditionalNotes { get; internal set; }
    public string? Observations { get; internal set; }
    public string? Diagnosis { get; internal set; }
    public string? TreatmentRecommendations { get; internal set; }
    public string? FollowUpRequirements { get; internal set; }
}
