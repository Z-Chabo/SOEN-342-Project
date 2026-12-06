using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

public partial class Program
{
    private static void ShowPatientAppointments(AppointmentService appointments,
        AvailabilityService availability, UserAccount user)
    {
        if (user.PatientId is not int patientId)
            throw new InvalidOperationException("This account is not linked to a patient record.");
        var booked = appointments.GetAppointmentsForPatient(patientId)
            .Where(appointment => appointment.Status == AppointmentStatus.Booked).ToArray();
        if (booked.Length == 0)
        {
            Console.WriteLine("You have no booked appointments.");
            return;
        }
        Console.WriteLine("\n--- Your booked appointments ---\n");
        foreach (var appointment in booked)
        {
            var professional = availability.FindProfessionalById(appointment.ProfessionalId);
            string with = professional is null
                ? $"Professional ID {appointment.ProfessionalId}"
                : $"{professional.Title} {professional.FirstName} {professional.LastName}";
            Console.WriteLine($"  ID: {appointment.Id}  |  With: {with}  |  " +
                $"{appointment.Start:yyyy-MM-dd HH:mm} - {appointment.End:HH:mm}  |  " +
                $"{ClinicName(availability, appointment.ClinicLocationId)}");
        }
    }

    private static void ShowPatientProfile(PatientService patients, UserAccount user)
    {
        if (user.PatientId is not int patientId)
            throw new InvalidOperationException("This account is not linked to a patient record.");
        Patient patient = patients.FindById(patientId)
            ?? throw new InvalidOperationException("The linked patient record could not be found.");
        Console.WriteLine("\n--- Patient information ---\n");
        Console.WriteLine($"  Patient ID:                 {patient.Id}");
        Console.WriteLine($"  Name:                       {patient.FirstName} {patient.LastName}");
        Console.WriteLine($"  Date of birth:              {patient.DateOfBirth:yyyy-MM-dd}");
        Console.WriteLine($"  Phone number:               {patient.PhoneNumber}");
        Console.WriteLine($"  RAMQ number:                {patient.RamqNumber ?? "Not provided"}");
        Console.WriteLine($"  Insurance number:           {patient.InsuranceNumber?.ToString(CultureInfo.InvariantCulture) ?? "Not provided"}\n");
    }

    private static void RegisterPatient(PatientService patients)
    {
        Console.WriteLine("\n--- Register a patient ---\n");
        string firstName = ReadRequired("First name: ");
        string lastName = ReadRequired("Last name: ");
        DateTime dateOfBirth = ReadDate("Date of birth");
        string phone = ReadRequired("Phone number: ");
        string? ramq = ReadOptional("RAMQ number (optional): ");
        int? insuranceNumber = ReadOptionalInteger("Insurance number (optional): ");
        var patient = patients.RegisterPatient(new PatientRegistrationData(firstName, lastName,
            dateOfBirth, phone, ramq, insuranceNumber));
        Console.WriteLine($"\nPatient registered.\nName: {patient.Name}\nPatient ID: {patient.Id}\n");
    }

    private static int? ReadOptionalInteger(string prompt)
    {
        while (true)
        {
            string? value = ReadOptional(prompt);
            if (string.IsNullOrEmpty(value)) return null;
            if (int.TryParse(value, out int number) && number > 0) return number;
            Console.WriteLine("Enter a positive whole number, or leave blank.");
        }
    }

    private static void ShowPatients(PatientService patients)
    {
        List<Patient>? matches = SearchPatients(patients);
        if (matches is null) return;
        ShowPatientSearchResults(matches);
    }

    private static List<Patient>? SearchPatients(PatientService patients)
    {
        Console.WriteLine("\n--- Find patients ---\n");
        Console.WriteLine("1. Insurance number (RAMQ or integer)\n2. Date of birth\n3. Phone number\n4. First or last name\n5. List all patients\n0. Return\n");
        string choice = ReadRequired("Search by: ");
        return choice switch
        {
            "1" => patients.SearchByInsuranceNumber(ReadRequired("Insurance number: ")),
            "2" => patients.SearchByDateOfBirth(ReadDate("Date of birth")),
            "3" => patients.SearchByPhoneNumber(ReadRequired("Phone number (full or partial): ")),
            "4" => patients.SearchByNameParts(ReadOptional("First name (or part): "),
                ReadOptional("Last name (or part): ")),
            "5" => patients.SearchByName(""),
            "0" => null,
            _ => throw new ArgumentException("Choose an option from 0 to 5.")
        };

    }

    private static void ShowPatientSearchResults(List<Patient> matches)
    {
        if (matches.Count == 0) Console.WriteLine("\nNo matching registered patients.\n");
        else Console.WriteLine("\n--- Matching patients ---\n");
        foreach (var patient in matches)
            Console.WriteLine($"  ID: {patient.Id}  |  {patient.Name}");
    }

    private static Patient? SelectPatient(PatientService patients, UserAccount? patientAccount = null)
    {
        if (patientAccount?.PatientId is int linkedPatientId)
            return patients.FindById(linkedPatientId)
                ?? throw new InvalidOperationException("This patient account is not linked to a patient record.");
        if (patientAccount is not null)
            throw new InvalidOperationException("This patient account is not linked to a patient record.");
        var registeredPatients = patients.SearchByName("");
        if (registeredPatients.Count == 0)
        {
            Console.WriteLine("There are no registered patients yet. Return to the menu and choose 'Register a patient' first.");
            return null;
        }
        Console.WriteLine("\nSelect a patient by entering the Patient ID shown below:\n");
        foreach (var registeredPatient in registeredPatients)
            Console.WriteLine($"Patient ID: {registeredPatient.Id} | {registeredPatient.Name}");
        Console.WriteLine("\nEnter 0 to return to the menu.\n");
        while (true)
        {
            string? input = Console.ReadLine()?.Trim();
            if (input is null || input == "0") return null;
            if (!int.TryParse(input, out int patientId) || patientId <= 0)
            {
                Console.WriteLine("Enter one of the Patient IDs listed above, or 0 to return.");
                continue;
            }
            Patient? patient = patients.FindById(patientId);
            if (patient is not null) return patient;
            Console.WriteLine("That ID is not in the registered patient list. Enter a listed Patient ID, or 0 to return.");
        }
    }
}
