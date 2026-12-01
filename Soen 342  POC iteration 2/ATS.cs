using System;
using System.Globalization;
using System.Linq;

public class Program
{
    public static void Main()
    {
        AvailabilityService availabilityService = new();
        AppointmentService appointmentService = new(availabilityService);
        PatientService patientService = new(availabilityService);
        AppointmentExportService exportService = new(availabilityService, new IcalNetExportGateway());
        Console.WriteLine("Welcome to Appointment Management.");

        while (true)
        {
            Console.WriteLine("\nAppointment Management");
            Console.WriteLine("1. Book an appointment");
            Console.WriteLine("2. Search for availability");
            Console.WriteLine("3. Create availability");
            Console.WriteLine("4. Import from CSV");
            Console.WriteLine("5. Export to CSV");
            Console.WriteLine("6. Register a patient");
            Console.WriteLine("7. Find or list registered patients");
            Console.WriteLine("8. Export appointments to iCalendar (.ics)");
            Console.WriteLine("9. Cancel an appointment");
            Console.WriteLine("0. Exit");
            Console.Write("Choose an option: ");

            string? choice = Console.ReadLine()?.Trim();
            switch (choice)
            {
                case "1":
                    RunAction(() => BookAppointment(availabilityService, appointmentService, patientService));
                    break;
                case "2":
                    RunAction(() => ShowAllAvailability(availabilityService));
                    break;
                case "3":
                    RunAction(() => ChooseAvailabilityType(availabilityService));
                    break;
                case "4":
                    CsvImport.importFromCSV(availabilityService);
                    break;
                case "5":
                    CsvExport.exportToCSV(availabilityService);
                    break;
                case "6":
                    RunAction(() => RegisterPatient(patientService));
                    break;
                case "7":
                    RunAction(() => ShowPatients(patientService));
                    break;
                case "8":
                    RunAction(() => CalendarExportConsole.Export(exportService));
                    break;
                case "9":
                    RunAction(() =>
                    {
                        appointmentService.CancelAppointment(int.Parse(ReadRequired("Appointment ID to cancel: ")));
                        Console.WriteLine("Appointment cancelled.");
                    });
                    break;
                case "0":
                    Console.WriteLine("you selected exit");
                    Console.WriteLine("Goodbye!");
                    return;
                case null:
                    Console.WriteLine("Goodbye!");
                    return;
                default:
                    Console.WriteLine("Please choose an option from 0 to 9.");
                    break;
            }
        }
    }

    private static bool HasAvailability(AvailabilityService service)
    {
        if (service.State.Availabilities.Count > 0) return true;
        Console.WriteLine("No availabilities exist. Create availability using option 3 or import from CSV using option 4.");
        return false;
    }

    private static string ReadRequired(string prompt)
    {
        Console.Write(prompt);
        string? value = Console.ReadLine();
        if (value is null) throw new OperationCanceledException();
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("A value is required. Please try again.");
        return value.Trim();
    }

    private static DateTime ReadDate() => DateTime.ParseExact(
        ReadRequired("Date (yyyy-MM-dd): "), "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static TimeSpan ReadTime(string prompt) => DateTime.ParseExact(
        ReadRequired(prompt + " (HH:mm): "), "HH:mm", CultureInfo.InvariantCulture).TimeOfDay;

    private static void RunAction(Action action)
    {
        try { action(); }
        catch (OperationCanceledException) { Console.WriteLine("Cancelled."); }
        catch (Exception error) when (error is ArgumentException || error is FormatException ||
            error is InvalidOperationException || error is OverflowException)
        {
            Console.WriteLine(error.Message);
        }
    }

    private static void ChooseAvailabilityType(AvailabilityService service)
    {
        string choice = ReadRequired("Availability type (1 = individual slot, 2 = repeating schedule): ");
        switch (choice)
        {
            case "1":
                CreateAvailability(service);
                break;
            case "2":
                MakeAvailability(service);
                break;
            default:
                throw new ArgumentException("Select availability type 1 or 2.");
        }
    }

    private static void MakeAvailability(AvailabilityService service)
    {
        int professionalId = int.Parse(ReadRequired("Professional ID: "));
        DateTime startDate = DateTime.ParseExact(ReadRequired("Start date (yyyy-MM-dd): "),
            "yyyy-MM-dd", CultureInfo.InvariantCulture);
        DateTime endDate = DateTime.ParseExact(ReadRequired("End date (yyyy-MM-dd): "),
            "yyyy-MM-dd", CultureInfo.InvariantCulture);
        DayOfWeek[] days = ReadRequired("Weekdays (e.g. Monday,Wednesday): ").Split(',')
            .Select(day => Enum.Parse<DayOfWeek>(day.Trim(), true)).ToArray();
        TimeSpan startTime = ReadTime("Daily start time");
        TimeSpan endTime = ReadTime("Daily end time");
        int minutes = int.Parse(ReadRequired("Slot duration in minutes: "));
        var slots = service.CreateRepeatingAvailability(professionalId, startDate, endDate,
            days, startTime, endTime, TimeSpan.FromMinutes(minutes));
        Console.WriteLine($"Created {slots.Count} availability slots.");
        foreach (var slot in slots)
            Console.WriteLine($"{slot.Start:yyyy-MM-dd HH:mm} - {slot.End:HH:mm}");
    }

    private static void CreateAvailability(AvailabilityService service)
    {
        string firstName = ReadRequired("Professional first name: ");
        string lastName = ReadRequired("Professional last name: ");
        string title = ReadRequired("Title: ");
        string specialty = ReadRequired("Specialty: ");
        DateTime date = ReadDate();
        TimeSpan start = ReadTime("Start time");
        TimeSpan end = ReadTime("End time");
        service.ImportAvailability(firstName, lastName, title, specialty, date.Add(start), date.Add(end));
        Console.WriteLine("Availability created.");
    }

    private static void ShowAllAvailability(AvailabilityService service)
    {
        if (!HasAvailability(service)) return;

        Console.WriteLine("\nFuture availability by professional:");
        foreach (var group in service.GetAllAvailabilities()
            .GroupBy(item => item.Slot.ProfessionalId).OrderBy(group => group.Key))
        {
            var professional = group.First().Professional;
            Console.WriteLine(professional is null
                ? $"\nProfessional ID: {group.Key}"
                : $"\n{professional.Title} {professional.FirstName} {professional.LastName} ({professional.Specialty}) — ID: {group.Key}");

            bool found = false;
            foreach (var date in group.Select(item => item.Slot.Start.Date).Distinct().OrderBy(date => date))
            {
                var availableStarts = service.SearchAvailability(group.Key, date).ToHashSet();
                foreach (var item in group.Where(item => availableStarts.Contains(item.Slot.Start))
                    .OrderBy(item => item.Slot.Start))
                {
                    Console.WriteLine($"  {item.Slot.Start:yyyy-MM-dd HH:mm} - {item.Slot.End:yyyy-MM-dd HH:mm}");
                    found = true;
                }
            }
            if (!found) Console.WriteLine("  No future available slots.");
        }
    }

    private static void RegisterPatient(PatientService patients)
    {
        var patient = patients.RegisterPatient(ReadRequired("Patient name: "));
        Console.WriteLine($"Registered {patient.Name}. Patient ID: {patient.Id}.");
    }

    private static void ShowPatients(PatientService patients)
    {
        Console.Write("Search patient name (leave blank to list all): ");
        string? search = Console.ReadLine();
        if (search is null) throw new OperationCanceledException();
        var matches = patients.SearchByName(search);
        if (matches.Count == 0) Console.WriteLine("No matching registered patients.");
        foreach (var patient in matches)
            Console.WriteLine($"{patient.Id}. {patient.Name}");
    }

    private static void BookAppointment(AvailabilityService availability,
        AppointmentService appointments, PatientService patients)
    {
        if (!HasAvailability(availability)) return;

        var professionals = availability.GetAllAvailabilities()
            .GroupBy(item => item.Slot.ProfessionalId)
            .OrderBy(group => group.Key)
            .Select(group => (Id: group.Key, Professional: group.First().Professional))
            .ToList();
        for (int i = 0; i < professionals.Count; i++)
        {
            var (id, professional) = professionals[i];
            Console.WriteLine(professional is null
                ? $"{i + 1}. Professional ID: {id}"
                : $"{i + 1}. {professional.Title} {professional.FirstName} {professional.LastName} ({professional.Specialty}) - ID: {id}");
        }
        int professionalOption = int.Parse(ReadRequired("Choose a professional (option number): "));
        if (professionalOption < 1 || professionalOption > professionals.Count)
            throw new ArgumentException("Select a valid option from the professional list.");
        int professionalId = professionals[professionalOption - 1].Id;
        DateTime date = ReadDate();
        var slots = availability.SearchAvailability(professionalId, date);
        if (slots.Count == 0)
        {
            Console.WriteLine("No available slots for this professional on this date. Try another date, create availability using option 3, or import from CSV using option 4.");
            return;
        }
        for (int i = 0; i < slots.Count; i++)
        {
            var slot = availability.State.Availabilities.Single(a =>
                a.ProfessionalId == professionalId && a.Start == slots[i]);
            Console.WriteLine($"{i + 1}. {slot.Start:HH:mm} - {slot.End:HH:mm}");
        }
        int selection = int.Parse(ReadRequired("Slot number: "));
        if (selection < 1 || selection > slots.Count)
            throw new ArgumentException("Select a slot from the list.");
        ShowPatients(patients);
        int patientId = int.Parse(ReadRequired("Registered patient ID (register new patients using option 6): "));
        Patient patient = patients.FindById(patientId)
            ?? throw new ArgumentException("Patient is not registered. Use option 6 to register first.");
        string method = ReadRequired("Booking method (1 = in clinic, 2 = by phone): ");
        if (method != "1" && method != "2")
            throw new ArgumentException("Select booking method 1 or 2.");
        Console.Write("Referral type (blank if none): ");
        string referralType = Console.ReadLine()?.Trim() ?? throw new OperationCanceledException();
        var appointment = appointments.BookAppointment(
            patient, professionalId, slots[selection - 1],
            method == "1" ? BookingMethod.InClinic : BookingMethod.ByPhone, referralType);
        Console.WriteLine($"Appointment {appointment.Id} booked for {appointment.Patient.Name} at {appointment.DateTime:yyyy-MM-dd HH:mm}.");
    }
}
