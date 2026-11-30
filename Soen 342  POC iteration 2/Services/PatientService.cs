using System;
using System.Collections.Generic;
using System.Linq;

public class PatientService
{
    private readonly ScheduleState state;

    public PatientService(AvailabilityService availabilityService)
    {
        ArgumentNullException.ThrowIfNull(availabilityService);
        state = availabilityService.State;
    }

    public Patient RegisterPatient(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A patient name is required.", nameof(name));

        lock (state.Sync)
        {
            var patient = new Patient
            {
                Id = checked(state.Patients.Select(p => p.Id).DefaultIfEmpty().Max() + 1),
                Name = name.Trim()
            };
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
