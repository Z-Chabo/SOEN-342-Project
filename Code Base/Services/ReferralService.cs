using System;
using System.Collections.Generic;
using System.Linq;

public sealed class ReferralService
{
    private readonly PatientService patients;
    private readonly AvailabilityService availability;
    private readonly ReferralMapper mapper;
    public ReferralService(PatientService patients, AvailabilityService availability, ReferralMapper mapper)
    { this.patients = patients ?? throw new ArgumentNullException(nameof(patients)); this.availability = availability ?? throw new ArgumentNullException(nameof(availability)); this.mapper = mapper ?? throw new ArgumentNullException(nameof(mapper)); }

    public Referral Create(int patientId, int? referringProfessionalId, string? externalProfessionalName,
        string? specialty, string reason, string priority, int? requestedProfessionalId = null)
    {
        Patient patient = patients.FindById(patientId) ?? throw new ArgumentException("Patient was not found.");
        string referrer;
        if (referringProfessionalId is int id)
        {
            var professional = availability.FindProfessionalById(id) ?? throw new ArgumentException("Referring professional was not found.");
            referrer = $"{professional.Title} {professional.FirstName} {professional.LastName}";
        }
        else referrer = Clean(externalProfessionalName) ?? throw new ArgumentException("A referring professional is required.");
        if (requestedProfessionalId is int targetId)
        {
            var target = availability.FindProfessionalById(targetId)
                ?? throw new ArgumentException("Requested professional was not found.", nameof(requestedProfessionalId));
            specialty = target.Specialty;
        }
        specialty = Clean(specialty) ?? throw new ArgumentException("Requested specialty or professional is required.");
        reason = Clean(reason) ?? throw new ArgumentException("Clinical reason is required.");
        priority = Clean(priority) ?? "Normal";
        var saved = mapper.Save(new Referral { PatientId = patient.Id, ReferringProfessionalId = referringProfessionalId,
            ReferringProfessionalName = referrer, RequestedSpecialty = specialty,
            RequestedProfessionalId = requestedProfessionalId,
            ClinicalReason = reason,
            Priority = priority, Status = "Pending" });
        AuditService.Record("Created referral", saved.Id);
        return saved;
    }

    public Referral CreateByDoctor(int patientId, int professionalId, string? specialty,
        string reason, string priority, int? requestedProfessionalId = null) =>
        Create(patientId, professionalId, null, specialty, reason, priority, requestedProfessionalId);

    public Referral CreateExternal(int patientId, string externalProfessionalName, string? specialty,
        string reason, string priority, int? requestedProfessionalId = null) =>
        Create(patientId, null, externalProfessionalName, specialty, reason, priority, requestedProfessionalId);

    public Referral[] GetForPatient(int patientId) => mapper.FindByPatient(patientId).ToArray();
    public Referral? FindById(int id) => mapper.FindById(id);
    public Referral UpdateStatus(int patientId, int referralId, string status)
    {
        if (!new[] { "Pending", "Accepted", "Rejected", "Completed" }.Contains(status, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("Status must be Pending, Accepted, Rejected, or Completed.");
        var referral = GetForPatient(patientId).SingleOrDefault(r => r.Id == referralId)
            ?? throw new ArgumentException("Referral was not found for this patient.");
        string normalized = new[] { "Pending", "Accepted", "Rejected", "Completed" }
            .First(s => s.Equals(status, StringComparison.OrdinalIgnoreCase));
        mapper.UpdateStatus(referral, normalized); referral.Status = normalized; AuditService.Record("Updated referral", referral.Id); return referral;
    }
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
