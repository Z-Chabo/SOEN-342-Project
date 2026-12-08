using System;
using System.Collections.Generic;
using System.Linq;

public sealed class WaitlistMapper
{
    private readonly WaitlistGateway gateway;
    private readonly PatientMapper patients;

    public WaitlistMapper(WaitlistGateway gateway, PatientMapper patients)
    {
        this.gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
        this.patients = patients ?? throw new ArgumentNullException(nameof(patients));
    }

    public WaitlistEntry Save(WaitlistEntry entry)
    {
        entry.Id = checked((int)gateway.Insert(entry));
        return entry;
    }

    public IReadOnlyList<WaitlistEntry> FindAll()
    {
        var entries = new List<WaitlistEntry>();
        foreach (var row in gateway.SelectAll())
        {
            Patient patient = patients.FindById(checked((int)row.PatientId))
                ?? throw new InvalidOperationException($"Patient {row.PatientId} for waitlist entry {row.Id} was not found.");
            entries.Add(new WaitlistEntry
            {
                Id = checked((int)row.Id), Patient = patient,
                RequestType = Enum.Parse<WaitlistRequestType>(row.RequestType),
                ProfessionalId = row.ProfessionalId is long id ? checked((int)id) : null,
                Specialty = row.Specialty, StartDate = row.StartDate,
                EndDate = row.EndDate, QueuePosition = row.QueuePosition
            });
        }
        return entries;
    }

    public void UpdatePosition(WaitlistEntry entry) => gateway.UpdatePosition(entry.Id, entry.QueuePosition);
    public void Delete(WaitlistEntry entry) => gateway.Delete(entry.Id);

    public void SaveOrder(IReadOnlyList<WaitlistEntry> ordered, WaitlistEntry? removed = null) =>
        gateway.SaveOrder(ordered.Select(entry => entry.Id).ToArray(), removed?.Id);
}
