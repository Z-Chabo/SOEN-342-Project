using System;
using System.Collections.Generic;
using System.Linq;

public class AvailabilityService
{
    internal ScheduleState State { get; } = new();
    private readonly Func<DateTime> now;
    private readonly MedicalProfessionalMapper? professionalMapper;
    private readonly AvailabilityMapper? availabilityMapper;
    private readonly ClinicLocationService? clinicLocations;

    public AvailabilityService(Func<DateTime>? now = null,
        MedicalProfessionalMapper? professionalMapper = null,
        AvailabilityMapper? availabilityMapper = null,
        ClinicLocationService? clinicLocations = null)
    {
        this.now = now ?? (() => DateTime.Now);
        this.professionalMapper = professionalMapper;
        this.availabilityMapper = availabilityMapper;
        this.clinicLocations = clinicLocations;
        if (professionalMapper is not null)
            State.Professionals.AddRange(professionalMapper.FindAll());
        if (availabilityMapper is not null)
            State.Availabilities.AddRange(availabilityMapper.FindAll());
    }

    public MedicalProfessional[] SearchProfessionalsByName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        lock (State.Sync)
            return State.Professionals
                .Where(p => ($"{p.FirstName} {p.LastName}").Contains(name.Trim(), StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p.LastName).ThenBy(p => p.FirstName).ThenBy(p => p.Id).ToArray();
    }

    public MedicalProfessional? FindProfessionalById(int professionalId)
    {
        if (professionalId <= 0) throw new ArgumentOutOfRangeException(nameof(professionalId));
        lock (State.Sync)
            return State.Professionals.FirstOrDefault(p => p.Id == professionalId);
    }

    public ClinicLocation[] GetClinicLocations() => clinicLocations?.GetAll() ?? Array.Empty<ClinicLocation>();

    public ClinicLocation[] GetClinicLocationsForProfessional(int professionalId) =>
        clinicLocations?.GetForProfessional(professionalId) ?? Array.Empty<ClinicLocation>();

    public ClinicLocation? FindClinicLocationById(int clinicLocationId) =>
        clinicLocations?.FindById(clinicLocationId);

    public ClinicLocation RegisterClinicLocation(string name) =>
        (clinicLocations ?? throw new InvalidOperationException("Clinic locations are not configured."))
            .RegisterOrFind(name);

    public List<(Availability Slot, MedicalProfessional? Professional, ClinicLocation? Clinic)> GetAllAvailabilities()
    {
        lock (State.Sync)
        {
            return State.Availabilities.Select(slot =>
                (slot, State.Professionals.FirstOrDefault(p => p.Id == slot.ProfessionalId),
                    clinicLocations?.FindById(slot.ClinicLocationId))).ToList();
        }
    }

    public List<Availability> GetAvailabilitiesForProfessional(int professionalId)
    {
        if (professionalId <= 0) throw new ArgumentOutOfRangeException(nameof(professionalId));
        lock (State.Sync)
            return State.Availabilities.Where(slot => slot.ProfessionalId == professionalId)
                .OrderBy(slot => slot.Start).ToList();
    }

    public Availability ImportAvailability(string firstName, string lastName, string title,
        string specialty, DateTime start, DateTime end, string clinicName)
    {
        lock (State.Sync)
        {
            var professional = State.Professionals.FirstOrDefault(p =>
                string.Equals(p.FirstName, firstName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(p.LastName, lastName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(p.Title, title, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(p.Specialty, specialty, StringComparison.OrdinalIgnoreCase));
            bool isNew = professional is null;
            professional ??= new MedicalProfessional
            {
                Id = professionalMapper is null
                    ? Math.Max(State.Professionals.Select(p => p.Id).DefaultIfEmpty().Max(),
                        State.Availabilities.Select(a => a.ProfessionalId).DefaultIfEmpty().Max()) + 1
                    : 0,
                FirstName = firstName, LastName = lastName, Title = title, Specialty = specialty
            };
            if (isNew && professionalMapper is not null)
                professional = professionalMapper.Save(professional);
            if (isNew) { State.Professionals.Add(professional); AuditService.Record("Registered professional", professional.Id); }
            ClinicLocation clinic = RegisterClinicLocation(clinicName);
            clinicLocations!.AssociateProfessional(professional.Id, clinic.Id);
            return CreateAvailability(professional.Id, start, end, clinic.Id);
        }
    }

    public Availability ImportAvailability(int professionalId, string firstName, string lastName,
        string title, string specialty, DateTime start, DateTime end, string clinicName)
    {
        if (professionalId <= 0)
            throw new ArgumentOutOfRangeException(nameof(professionalId));

        lock (State.Sync)
        {
            var professional = State.Professionals.FirstOrDefault(p => p.Id == professionalId);
            if (professional is not null &&
                (!string.Equals(professional.FirstName, firstName, StringComparison.OrdinalIgnoreCase) ||
                 !string.Equals(professional.LastName, lastName, StringComparison.OrdinalIgnoreCase) ||
                 !string.Equals(professional.Title, title, StringComparison.OrdinalIgnoreCase) ||
                 !string.Equals(professional.Specialty, specialty, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException($"Professional ID {professionalId} is already assigned to different details.");

            bool isNew = professional is null;
            if (isNew && State.Professionals.Any(p =>
                    string.Equals(p.FirstName, firstName, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(p.LastName, lastName, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(p.Title, title, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(p.Specialty, specialty, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("These professional details are already registered under a different ID.");

            professional ??= new MedicalProfessional
            {
                Id = professionalId, FirstName = firstName, LastName = lastName,
                Title = title, Specialty = specialty
            };
            if (isNew && professionalMapper is not null)
                professional = professionalMapper.SaveWithId(professional);
            if (isNew) { State.Professionals.Add(professional); AuditService.Record("Registered professional", professional.Id); }
            ClinicLocation clinic = RegisterClinicLocation(clinicName);
            clinicLocations!.AssociateProfessional(professional.Id, clinic.Id);
            return CreateAvailability(professional.Id, start, end, clinic.Id);
        }
    }

    public Availability CreateAvailability(int professionalId, DateTime start, DateTime end,
        int clinicLocationId = 0)
    {
        if (professionalId <= 0)
            throw new ArgumentOutOfRangeException(nameof(professionalId));
        if (end <= start)
            throw new ArgumentException("End must be after start.", nameof(end));

        lock (State.Sync)
        {
            if (State.Availabilities.Any(a => a.ProfessionalId == professionalId &&
                start < a.End && end > a.Start))
                throw new InvalidOperationException("The availability overlaps an existing slot.");

            if (clinicLocationId > 0)
                (clinicLocations ?? throw new InvalidOperationException("Clinic locations are not configured."))
                    .AssociateProfessional(professionalId, clinicLocationId);
            else if (clinicLocations is not null)
                throw new ArgumentOutOfRangeException(nameof(clinicLocationId), "Select a clinic location.");

            var availability = new Availability
            {
                Id = availabilityMapper is null ? State.Availabilities.Count + 1 : 0,
                ProfessionalId = professionalId,
                Start = start,
                End = end,
                ClinicLocationId = clinicLocationId
            };
            if (availabilityMapper is not null) availability = availabilityMapper.Save(availability);
            State.Availabilities.Add(availability);
            AuditService.Record("Created availability", availability.Id);
            return availability;
        }
    }

    // Dates are inclusive. Each selected weekday repeats throughout the range.
    public List<Availability> CreateRepeatingAvailability(
        int professionalId, DateTime startDate, DateTime endDate,
        IEnumerable<DayOfWeek> daysOfWeek, TimeSpan startTime,
        TimeSpan endTime, TimeSpan slotDuration, int clinicLocationId = 0)
    {
        if (professionalId <= 0)
            throw new ArgumentOutOfRangeException(nameof(professionalId));
        if (endDate.Date < startDate.Date)
            throw new ArgumentException("End date must not precede start date.", nameof(endDate));
        ArgumentNullException.ThrowIfNull(daysOfWeek);
        var days = daysOfWeek.ToHashSet();
        if (days.Count == 0 || days.Any(day => !Enum.IsDefined(day)))
            throw new ArgumentException("Select at least one valid weekday.", nameof(daysOfWeek));
        if (startTime < TimeSpan.Zero || endTime >= TimeSpan.FromDays(1) || endTime <= startTime)
            throw new ArgumentException("Daily times must be within one day, with end after start.");
        if (slotDuration <= TimeSpan.Zero || (endTime - startTime).Ticks % slotDuration.Ticks != 0)
            throw new ArgumentException("A positive slot duration must divide the daily time range exactly.", nameof(slotDuration));

        var slots = new List<(DateTime Start, DateTime End)>();
        for (var date = startDate.Date; ; date = date.AddDays(1))
        {
            if (days.Contains(date.DayOfWeek))
                for (var time = startTime; time < endTime; time += slotDuration)
                    slots.Add((date.Add(time), date.Add(time + slotDuration)));
            if (date == endDate.Date)
                break;
        }

        lock (State.Sync)
        {
            // Check the whole schedule before saving so conflicts cannot leave a partial schedule.
            if (slots.Any(slot => State.Availabilities.Any(a =>
                a.ProfessionalId == professionalId && slot.Start < a.End && slot.End > a.Start)))
                throw new InvalidOperationException("The repeating schedule overlaps an existing slot.");

            if (clinicLocationId > 0)
                (clinicLocations ?? throw new InvalidOperationException("Clinic locations are not configured."))
                    .AssociateProfessional(professionalId, clinicLocationId);
            else if (clinicLocations is not null)
                throw new ArgumentOutOfRangeException(nameof(clinicLocationId), "Select a clinic location.");

            return slots.Select(slot => CreateAvailability(professionalId, slot.Start, slot.End, clinicLocationId)).ToList();
        }
    }

    // Use case 1: Search for Availability
    public List<DateTime> SearchAvailability(
        int professionalId, DateTime date)
    {
        if (professionalId <= 0)
            throw new ArgumentOutOfRangeException(nameof(professionalId));

        lock (State.Sync)
        {
            return FindAvailableSlots(professionalId, date, now());
        }
    }

    private List<DateTime> FindAvailableSlots(
        int professionalId, DateTime date, DateTime currentTime)
    {
        return State.Availabilities
            .Where(slot => slot.ProfessionalId == professionalId &&
                slot.Start.Date == date.Date && slot.Start > currentTime &&
                !State.Appointments.Any(a => a.Status == AppointmentStatus.Booked &&
                    a.ProfessionalId == professionalId &&
                    a.DateTime == slot.Start))
            .OrderBy(slot => slot.Start)
            .Select(slot => slot.Start)
            .ToList();
    }

}
