public sealed class Referral
{
    public int Id { get; init; }
    public int PatientId { get; init; }
    public int? ReferringProfessionalId { get; init; }
    public string ReferringProfessionalName { get; init; } = string.Empty;
    public string RequestedSpecialty { get; init; } = string.Empty;
    public int? RequestedProfessionalId { get; init; }
    public string ClinicalReason { get; init; } = string.Empty;
    public string Priority { get; init; } = "Normal";
    public string Status { get; internal set; } = "Pending";
}
