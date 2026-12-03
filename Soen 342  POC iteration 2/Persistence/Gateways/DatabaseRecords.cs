using System;

public sealed record PatientRecord(long Id, string Name);
public sealed record MedicalProfessionalRecord(long Id, string FirstName,
    string LastName, string Title, string Specialty);
public sealed record AvailabilityRecord(long Id, long ProfessionalId,
    DateTime Start, DateTime End);
public sealed record AppointmentRecord(long Id, long PatientId, long ProfessionalId,
    DateTime Start, DateTime End, string? ReferralType, int Status, int Method, string? AdditionalNotes);
