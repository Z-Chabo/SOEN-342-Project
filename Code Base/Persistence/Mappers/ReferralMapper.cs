using System;
using System.Collections.Generic;

public sealed class ReferralMapper
{
    private readonly ReferralGateway gateway;
    public ReferralMapper(ReferralGateway gateway) => this.gateway = gateway;

    public Referral Save(Referral referral)
    {
        long id = gateway.Insert(referral.PatientId, referral.ReferringProfessionalId,
            referral.ReferringProfessionalName, referral.RequestedSpecialty,
            referral.ClinicalReason, referral.Priority, referral.Status, referral.RequestedProfessionalId);
        return new Referral { Id = checked((int)id), PatientId = referral.PatientId,
            ReferringProfessionalId = referral.ReferringProfessionalId,
            ReferringProfessionalName = referral.ReferringProfessionalName,
            RequestedSpecialty = referral.RequestedSpecialty,
            RequestedProfessionalId = referral.RequestedProfessionalId,
            ClinicalReason = referral.ClinicalReason, Priority = referral.Priority, Status = referral.Status };
    }

    public IReadOnlyList<Referral> FindByPatient(int patientId) =>
        MapMany(gateway.SelectByPatient(patientId));

    public Referral? FindById(int id)
    {
        var row = gateway.SelectById(id);
        return row is null ? null : Map(row);
    }

    public void UpdateStatus(Referral referral, string status)
    {
        if (gateway.UpdateStatus(referral.Id, status) == 0)
            throw new InvalidOperationException($"Referral {referral.Id} was not found.");
    }

    private static IReadOnlyList<Referral> MapMany(IEnumerable<ReferralRecord> rows)
    {
        var result = new List<Referral>();
        foreach (var row in rows) result.Add(Map(row));
        return result;
    }
    private static Referral Map(ReferralRecord row) => new() { Id = checked((int)row.Id),
        PatientId = checked((int)row.PatientId), ReferringProfessionalId = row.ReferringProfessionalId is long id ? checked((int)id) : null,
        ReferringProfessionalName = row.ReferringProfessionalName, RequestedSpecialty = row.RequestedSpecialty,
        RequestedProfessionalId = row.RequestedProfessionalId is long targetId ? checked((int)targetId) : null,
        ClinicalReason = row.ClinicalReason,
        Priority = row.Priority, Status = row.Status };
}
