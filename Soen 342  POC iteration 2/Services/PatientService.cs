using System;
using System.Collections.Generic;
using System.Linq;

public class PatientService
{
    private readonly ScheduleState state;
    private readonly PatientMapper? mapper;

    public PatientService(AvailabilityService availabilityService, PatientMapper? mapper = null)
    {
        ArgumentNullException.ThrowIfNull(availabilityService);
        state = availabilityService.State;
        this.mapper = mapper;
        if (mapper is not null) state.Patients.AddRange(mapper.FindAll());
    }

    public Patient RegisterPatient(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A patient name is required.", nameof(name));

        lock (state.Sync)
        {
            var patient = new Patient
            {
                Id = mapper is null ? checked(state.Patients.Select(p => p.Id).DefaultIfEmpty().Max() + 1) : 0,
                Name = name.Trim()
            };
            if (mapper is not null) patient = mapper.Save(patient);
            state.Patients.Add(patient);
            return patient;
        }
    }

    public Patient? FindById(int id)
    {
        if (id <= 0) throw new ArgumentOutOfRangeException(nameof(id));
        lock (state.Sync)
            return state.Patients.SingleOrDefault(p => p.Id == id);
    }

    // An empty search lists all patients. Names are not unique identifiers.
    public List<Patient> SearchByName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        lock (state.Sync)
            return state.Patients
                .Where(p => p.Name.Contains(name.Trim(), StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p.Name).ThenBy(p => p.Id).ToList();
    }
}
