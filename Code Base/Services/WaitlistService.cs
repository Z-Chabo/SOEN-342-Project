using System;
using System.Linq;

public sealed class WaitlistService
{
    private readonly ScheduleState state;
    private readonly WaitlistMapper? mapper;

    public WaitlistService(AvailabilityService availability, WaitlistMapper? mapper = null)
    {
        ArgumentNullException.ThrowIfNull(availability);
        state = availability.State;
        this.mapper = mapper;
        if (mapper is not null) state.WaitlistEntries.AddRange(mapper.FindAll());
    }

    public WaitlistEntry Add(Patient patient, WaitlistRequestType requestType,
        int? professionalId = null, string? specialty = null,
        DateTime? startDate = null, DateTime? endDate = null)
    {
        ArgumentNullException.ThrowIfNull(patient);
        if (!Enum.IsDefined(requestType)) throw new ArgumentOutOfRangeException(nameof(requestType));
        if (patient.Id <= 0) throw new ArgumentException("Select a registered patient.", nameof(patient));

        switch (requestType)
        {
            case WaitlistRequestType.Professional when professionalId is null or <= 0:
                throw new ArgumentException("Select a professional for this waitlist request.", nameof(professionalId));
            case WaitlistRequestType.Specialty when string.IsNullOrWhiteSpace(specialty):
                throw new ArgumentException("Enter a specialty for this waitlist request.", nameof(specialty));
            case WaitlistRequestType.DateRange when startDate is null || endDate is null || endDate.Value.Date < startDate.Value.Date:
                throw new ArgumentException("Enter a valid date range for this waitlist request.");
        }

        lock (state.Sync)
        {
            Patient registeredPatient = state.Patients.SingleOrDefault(p => p.Id == patient.Id)
                ?? throw new ArgumentException("Patient is not registered.", nameof(patient));
            if (requestType == WaitlistRequestType.Professional &&
                !state.Professionals.Any(p => p.Id == professionalId))
                throw new ArgumentException("Professional was not found.", nameof(professionalId));
            var entry = new WaitlistEntry
            {
                Patient = registeredPatient, RequestType = requestType,
                ProfessionalId = requestType == WaitlistRequestType.Professional ? professionalId : null,
                Specialty = requestType == WaitlistRequestType.Specialty ? specialty!.Trim() : null,
                StartDate = requestType == WaitlistRequestType.DateRange ? startDate!.Value.Date : null,
                EndDate = requestType == WaitlistRequestType.DateRange ? endDate!.Value.Date : null,
                QueuePosition = state.WaitlistEntries.Count + 1
            };
            if (mapper is not null) mapper.Save(entry);
            else entry.Id = state.WaitlistEntries.Select(e => e.Id).DefaultIfEmpty().Max() + 1;
            state.WaitlistEntries.Add(entry);
            AuditService.Record("Added waitlist entry", entry.Id);
            return entry;
        }
    }

    public WaitlistEntry[] GetAll()
    {
        lock (state.Sync)
            return state.WaitlistEntries.OrderBy(e => e.QueuePosition).ThenBy(e => e.Id).ToArray();
    }

    public void ChangePriority(int entryId, int newPosition)
    {
        if (entryId <= 0) throw new ArgumentOutOfRangeException(nameof(entryId));
        lock (state.Sync)
        {
            var ordered = state.WaitlistEntries.OrderBy(e => e.QueuePosition).ThenBy(e => e.Id).ToList();
            var entry = ordered.SingleOrDefault(e => e.Id == entryId)
                ?? throw new ArgumentException("Waitlist entry was not found.", nameof(entryId));
            if (newPosition < 1 || newPosition > ordered.Count)
                throw new ArgumentOutOfRangeException(nameof(newPosition), $"Choose a position from 1 to {ordered.Count}.");
            ordered.Remove(entry);
            ordered.Insert(newPosition - 1, entry);
            SaveOrder(ordered);
            AuditService.Record("Reordered waitlist entry", entryId);
        }
    }

    public void Remove(int entryId)
    {
        if (entryId <= 0) throw new ArgumentOutOfRangeException(nameof(entryId));
        lock (state.Sync)
        {
            var entry = state.WaitlistEntries.SingleOrDefault(e => e.Id == entryId)
                ?? throw new ArgumentException("Waitlist entry was not found.", nameof(entryId));
            var remaining = state.WaitlistEntries.Where(e => e.Id != entryId)
                .OrderBy(e => e.QueuePosition).ThenBy(e => e.Id).ToList();
            SaveOrder(remaining, entry);
            AuditService.Record("Removed waitlist entry", entryId);
        }
    }

    private void SaveOrder(System.Collections.Generic.IReadOnlyList<WaitlistEntry> ordered, WaitlistEntry? removed = null)
    {
        // Do not change the live queue until every database write has committed.
        mapper?.SaveOrder(ordered, removed);
        for (int index = 0; index < ordered.Count; index++)
            ordered[index].QueuePosition = index + 1;
        if (removed is not null) state.WaitlistEntries.Remove(removed);
    }
}
