using System;

public class Appointment
{
    public int Id { get; init; }
    public Patient Patient { get; init; } = null!;
    public int ProfessionalId { get; init; }
    public DateTime DateTime { get; init; }
    public DateTime End { get; init; }
    public string? ReferralType { get; init; }
    public AppointmentStatus Status { get; internal set; } = AppointmentStatus.Booked;
    public string CalendarUid { get; init; } = Guid.NewGuid().ToString("N") + "@ats";
    public string? AdditionalNotes { get; internal set; }
    public BookingMethod Method { get; init; }
}
