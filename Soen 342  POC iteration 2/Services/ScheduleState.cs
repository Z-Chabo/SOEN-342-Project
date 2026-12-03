using System.Collections.Generic;

// Services share state and a lock so registration, booking, cancellation, and
// calendar export snapshots observe consistent scheduling data.
internal sealed class ScheduleState
{
    internal List<Patient> Patients { get; } = new();
    internal List<MedicalProfessional> Professionals { get; } = new();
    internal List<Availability> Availabilities { get; } = new();
    internal List<Appointment> Appointments { get; } = new();
    internal List<WaitlistEntry> WaitlistEntries { get; } = new();
    internal object Sync { get; } = new();
}
