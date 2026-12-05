using System;

public sealed record PatientRecord(long Id, string Name, string? FirstName, string? LastName,
    DateTime? DateOfBirth, string? PhoneNumber, string? RamqNumber, string? InsuranceNumber);
public sealed record MedicalProfessionalRecord(long Id, string FirstName,
    string LastName, string Title, string Specialty);
public sealed record AvailabilityRecord(long Id, long ProfessionalId,
    DateTime Start, DateTime End, long ClinicLocationId);
public sealed record ClinicLocationRecord(long Id, string Name);
public sealed record ProfessionalClinicLocationRecord(long ProfessionalId, long ClinicLocationId);
public sealed record AppointmentRecord(long Id, long PatientId, long ProfessionalId,
    DateTime Start, DateTime End, string? ReferralType, long? ReferralId, int Status, bool Arrived, DateTime? ArrivalTime,
    long ClinicLocationId, string? AdditionalNotes,
    string? Observations, string? Diagnosis, string? TreatmentRecommendations, string? FollowUpRequirements);
public sealed record ReferralRecord(long Id, long PatientId, long? ReferringProfessionalId,
    string ReferringProfessionalName, string? RequestedSpecialty, string? RequestedProfessionalName,
    string ClinicalReason, string Priority, string Status);
