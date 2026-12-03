using System;

public class Patient
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string FirstName { get; init; } = "";
    public string LastName { get; init; } = "";
    public DateTime? DateOfBirth { get; init; }
    public string PhoneNumber { get; init; } = "";
    public string? RamqNumber { get; init; }
    public string? InsuranceNumber { get; init; }
}

public sealed record PatientRegistrationData(string FirstName, string LastName,
    DateTime DateOfBirth, string PhoneNumber, string? RamqNumber, string? InsuranceNumber);
