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
            if (mapper is not null)
                throw new ArgumentException("First name, last name, date of birth, and phone number are required.", nameof(name));
            var patient = new Patient
            {
                Id = mapper is null ? checked(state.Patients.Select(p => p.Id).DefaultIfEmpty().Max() + 1) : 0,
                Name = name.Trim()
            };
            if (mapper is not null) patient = mapper.Save(patient);
            state.Patients.Add(patient);
            AuditService.Record("Registered patient", patient.Id);
            return patient;
        }
    }

    public Patient RegisterPatient(PatientRegistrationData details)
    {
        ArgumentNullException.ThrowIfNull(details);
        if (string.IsNullOrWhiteSpace(details.FirstName)) throw new ArgumentException("First name is required.", nameof(details));
        if (string.IsNullOrWhiteSpace(details.LastName)) throw new ArgumentException("Last name is required.", nameof(details));
        if (details.DateOfBirth.Date > DateTime.Today) throw new ArgumentException("Date of birth cannot be in the future.", nameof(details));
        if (string.IsNullOrWhiteSpace(details.PhoneNumber)) throw new ArgumentException("Phone number is required.", nameof(details));
        string first = details.FirstName.Trim();
        string last = details.LastName.Trim();
        lock (state.Sync)
        {
            if (!string.IsNullOrWhiteSpace(details.RamqNumber) && state.Patients.Any(p =>
                    string.Equals(p.RamqNumber, details.RamqNumber.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("That RAMQ number is already registered.", nameof(details));
            if (!string.IsNullOrWhiteSpace(details.InsuranceNumber) && state.Patients.Any(p =>
                    string.Equals(p.InsuranceNumber, details.InsuranceNumber.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("That private insurance number is already registered.", nameof(details));
            var patient = new Patient
            {
                Id = mapper is null ? checked(state.Patients.Select(p => p.Id).DefaultIfEmpty().Max() + 1) : 0,
                Name = $"{first} {last}", FirstName = first, LastName = last,
                DateOfBirth = details.DateOfBirth.Date, PhoneNumber = details.PhoneNumber.Trim(),
                RamqNumber = string.IsNullOrWhiteSpace(details.RamqNumber) ? null : details.RamqNumber.Trim(),
                InsuranceNumber = string.IsNullOrWhiteSpace(details.InsuranceNumber) ? null : details.InsuranceNumber.Trim()
            };
            if (mapper is not null) patient = mapper.Save(patient);
            state.Patients.Add(patient);
            AuditService.Record("Registered patient", patient.Id);
            return patient;
        }
    }

    public Patient? FindById(int id)
    {
        if (id <= 0) throw new ArgumentOutOfRangeException(nameof(id));
        lock (state.Sync)
            return state.Patients.SingleOrDefault(p => p.Id == id);
    }

    public Patient? FindByRamqNumber(string number)
    {
        if (string.IsNullOrWhiteSpace(number)) return null;
        lock (state.Sync)
            return state.Patients.SingleOrDefault(p => string.Equals(p.RamqNumber,
                number.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public Patient? FindByInsuranceNumber(string number)
    {
        if (string.IsNullOrWhiteSpace(number)) return null;
        lock (state.Sync)
            return state.Patients.SingleOrDefault(p => string.Equals(p.InsuranceNumber,
                number.Trim(), StringComparison.OrdinalIgnoreCase));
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

    public List<Patient> SearchByInsuranceNumber(string number)
    {
        if (string.IsNullOrWhiteSpace(number)) return new List<Patient>();
        string query = number.Trim();
        lock (state.Sync)
            return state.Patients.Where(p =>
                    string.Equals(p.RamqNumber, query, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(p.InsuranceNumber, query, StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p.Name).ThenBy(p => p.Id).ToList();
    }

    public List<Patient> SearchByDateOfBirth(DateTime dateOfBirth)
    {
        DateTime date = dateOfBirth.Date;
        lock (state.Sync)
            return state.Patients.Where(p => p.DateOfBirth?.Date == date)
                .OrderBy(p => p.Name).ThenBy(p => p.Id).ToList();
    }

    public List<Patient> SearchByPhoneNumber(string number)
    {
        if (string.IsNullOrWhiteSpace(number)) return new List<Patient>();
        string query = number.Trim();
        string digits = new string(query.Where(char.IsDigit).ToArray());
        lock (state.Sync)
            return state.Patients.Where(p =>
                {
                    string phone = p.PhoneNumber ?? string.Empty;
                    if (digits.Length == 0) return phone.Contains(query, StringComparison.OrdinalIgnoreCase);
                    string phoneDigits = new string(phone.Where(char.IsDigit).ToArray());
                    return phoneDigits.Contains(digits, StringComparison.Ordinal);
                })
                .OrderBy(p => p.Name).ThenBy(p => p.Id).ToList();
    }

    public List<Patient> SearchByNameParts(string? firstName, string? lastName)
    {
        string first = firstName?.Trim() ?? string.Empty;
        string last = lastName?.Trim() ?? string.Empty;
        if (first.Length == 0 && last.Length == 0)
            throw new ArgumentException("Enter at least part of a first name or last name.");

        lock (state.Sync)
            return state.Patients.Where(p =>
                    (first.Length == 0 || p.FirstName.Contains(first, StringComparison.OrdinalIgnoreCase)) &&
                    (last.Length == 0 || p.LastName.Contains(last, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(p => p.Name).ThenBy(p => p.Id).ToList();
    }
}
