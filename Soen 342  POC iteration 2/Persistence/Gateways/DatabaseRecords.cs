using System;

public sealed record PatientRecord(long Id, string Name, string? FirstName, string? LastName,
    DateTime? DateOfBirth, string? PhoneNumber, string? RamqNumber, string? InsuranceNumber);
public sealed record MedicalProfessionalRecord(long Id, string FirstName,
    string LastName, string Title, string Specialty);
public sealed record AvailabilityRecord(long Id, long ProfessionalId,
    DateTime Start, DateTime End);
public sealed record AppointmentRecord(long Id, long PatientId, long ProfessionalId,
    DateTime Start, DateTime End, string? ReferralType, int Status, bool Arrived, DateTime? ArrivalTime, string? AdditionalNotes,
    string? Observations, string? Diagnosis, string? TreatmentRecommendations, string? FollowUpRequirements);
