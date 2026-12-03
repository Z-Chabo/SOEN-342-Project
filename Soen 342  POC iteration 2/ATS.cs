using System;
using System.Globalization;
using System.Linq;

public class Program
{
    public static void Main()
    {
        var databaseConnection = new DatabaseConnection();
        new DatabaseInitializer(databaseConnection).Initialize();

        var patientMapper = new PatientMapper(new PatientGateway(databaseConnection));
        var professionalMapper = new MedicalProfessionalMapper(new MedicalProfessionalGateway(databaseConnection));
        var availabilityMapper = new AvailabilityMapper(new AvailabilityGateway(databaseConnection));
        var appointmentMapper = new AppointmentMapper(new AppointmentGateway(databaseConnection), patientMapper);
        AvailabilityService availabilityService = new(null, professionalMapper, availabilityMapper);
        AppointmentService appointmentService = new(availabilityService, appointmentMapper);
        PatientService patientService = new(availabilityService, patientMapper);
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
            Console.WriteLine("10. Finalize an appointment *after appointment*");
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
                        while (true)
                        {
                            try
                            {
                                int id = int.Parse(ReadRequired("Appointment ID to cancel: "));
                                appointmentService.CancelAppointment(id);
                                Console.WriteLine("Appointment cancelled.");
                                break;
                            }
                            catch (FormatException) { Console.WriteLine("Enter a numeric appointment ID."); }
                            catch (OverflowException) { Console.WriteLine("Enter a numeric appointment ID in the valid range."); }
                            catch (ArgumentException error) { Console.WriteLine(error.Message + " Try again."); }
                        }
                    });
                    break;
                case "10":
                    RunAction(() => FinalizeAppointment(appointmentService, availabilityService));
                    break;
                case "0":
                    Console.WriteLine("you selected exit");
                    Console.WriteLine("Goodbye!");
                    return;
                case null:
                    Console.WriteLine("Goodbye!");
                    return;
                default:
                    Console.WriteLine("Please choose an option from 0 to 10.");
                    break;
            }
        }
    }

    private static void FinalizeAppointment(AppointmentService service, AvailabilityService availability)
    {
        var doctors = availability.SearchProfessionalsByName(ReadRequired("Doctor name: "));
        if (doctors.Length == 0)
        {
            Console.WriteLine("No doctors found with that name.");
            return;
        }
        for (int i = 0; i < doctors.Length; i++)
            Console.WriteLine($"{i + 1}. {doctors[i].FirstName} {doctors[i].LastName} ({doctors[i].Specialty}) - ID: {doctors[i].Id}");
        int choice = 1;
        if (doctors.Length > 1)
            while (!int.TryParse(ReadRequired("Choose a doctor (option number): "), out choice) || choice < 1 || choice > doctors.Length)
                Console.WriteLine("Choose a doctor from the list.");
        int professionalId = doctors[choice - 1].Id;

        while (true)
        {
            var appointments = service.GetAppointmentsForProfessional(professionalId)
                .Where(a => a.Status == AppointmentStatus.Booked).ToArray();
            if (appointments.Length == 0)
            {
                Console.WriteLine("No appointments awaiting finalization for this doctor.");
                return;
            }
            foreach (var appointment in appointments)
                Console.WriteLine($"ID: {appointment.Id} | {appointment.Patient.Name} | {appointment.DateTime:yyyy-MM-dd HH:mm} - {appointment.End:HH:mm} | {appointment.Status}");
            Console.Write("Appointment ID to finalize (blank to list again, 0 to return): ");
            string? input = Console.ReadLine();
            if (input is null || input.Trim() == "0") return;
            if (string.IsNullOrWhiteSpace(input)) continue;
            if (!int.TryParse(input, out int id) || id <= 0)
            {
                Console.WriteLine("Enter a positive numeric appointment ID.");
                continue;
            }
            if (!appointments.Any(a => a.Id == id))
            {
                Console.WriteLine("Select a booked appointment from this doctor's list.");
                continue;
            }
            Console.Write("Additional notes (blank if none): ");
            string? notes = Console.ReadLine();
            if (notes is null) return;
            service.FinalizeAppointment(id, notes);
            Console.WriteLine($"Appointment {id} finalized and marked Completed.");
            return;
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
        while (true)
        {
            Console.Write(prompt);
            string? value = Console.ReadLine();
            if (value is null) throw new OperationCanceledException();
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
            Console.WriteLine("A value is required. Please try again.");
        }
    }

    private static DateTime ReadDate(string prompt = "Date")
    {
        while (true)
        {
            try
            {
                return DateTime.ParseExact(ReadRequired(prompt + " (yyyy-M-d): "),
                    new[] { "yyyy-M-d", "yyyy-MM-dd" }, CultureInfo.InvariantCulture,
                    DateTimeStyles.None);
            }
            catch (FormatException)
            {
                Console.WriteLine("Enter the date as yyyy-M-d, for example 3030-7-5.");
            }
        }
    }

    private static TimeSpan ReadTime(string prompt)
    {
        while (true)
        {
            try
            {
                return DateTime.ParseExact(ReadRequired(prompt + " (h:mm AM/PM): "),
                    new[] { "h:mm tt", "hh:mm tt" }, CultureInfo.InvariantCulture,
                    DateTimeStyles.None).TimeOfDay;
            }
            catch (FormatException)
            {
                Console.WriteLine("Enter a 12-hour time with AM or PM, for example 5:30 PM.");
            }
        }
    }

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
        while (true)
        {
            string choice = ReadRequired("Availability type (1 = individual slot, 2 = repeating schedule): ");
            if (choice == "1") { CreateAvailability(service); return; }
            if (choice == "2") { MakeAvailability(service); return; }
            Console.WriteLine("Select 1 or 2.");
        }
    }

    private static void MakeAvailability(AvailabilityService service)
    {
        int professionalId;
        while (!int.TryParse(ReadRequired("Professional ID: "), out professionalId) || professionalId <= 0)
            Console.WriteLine("Enter a positive numeric professional ID.");
        DateTime startDate = ReadDate("Start date");
        DateTime endDate = ReadDate("End date");
        DayOfWeek[] days;
        while (true)
        {
            string[] names = ReadRequired("Weekdays (e.g. Monday,Wednesday): ").Split(',');
            var parsedDays = new System.Collections.Generic.List<DayOfWeek>();
            bool valid = names.Length > 0;
            foreach (string name in names)
            {
                if (!Enum.TryParse(name.Trim(), true, out DayOfWeek day) || !Enum.IsDefined(day))
                {
                    valid = false;
                    break;
                }
                parsedDays.Add(day);
            }
            if (valid) { days = parsedDays.ToArray(); break; }
            Console.WriteLine("Enter valid weekday names separated by commas.");
        }
        TimeSpan startTime = ReadTime("Daily start time");
        TimeSpan endTime = ReadTime("Daily end time");
        int minutes;
        while (!int.TryParse(ReadRequired("Slot duration in minutes: "), out minutes) || minutes <= 0)
            Console.WriteLine("Enter a positive whole number of minutes.");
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
        int professionalOption;
        while (!int.TryParse(ReadRequired("Choose a professional (option number): "), out professionalOption) ||
               professionalOption < 1 || professionalOption > professionals.Count)
            Console.WriteLine("Enter one of the listed option numbers.");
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
        int selection;
        while (!int.TryParse(ReadRequired("Slot number: "), out selection) || selection < 1 || selection > slots.Count)
            Console.WriteLine("Enter one of the listed slot numbers.");
        ShowPatients(patients);
        Patient? patient = null;
        while (patient is null)
        {
            if (!int.TryParse(ReadRequired("Registered patient ID (register new patients using option 6): "), out int patientId) || patientId <= 0)
            {
                Console.WriteLine("Enter a positive numeric patient ID.");
                continue;
            }
            patient = patients.FindById(patientId);
            if (patient is null) Console.WriteLine("Patient not found. Enter a registered patient ID.");
        }
        string method;
        while (true)
        {
            method = ReadRequired("Booking method (1 = in clinic, 2 = by phone): ");
            if (method == "1" || method == "2") break;
            Console.WriteLine("Select 1 or 2.");
        }
        Console.Write("Referral type (blank if none): ");
        string referralType = Console.ReadLine()?.Trim() ?? throw new OperationCanceledException();
        var appointment = appointments.BookAppointment(
            patient, professionalId, slots[selection - 1],
            method == "1" ? BookingMethod.InClinic : BookingMethod.ByPhone, referralType);
        Console.WriteLine($"Appointment {appointment.Id} booked for {appointment.Patient.Name} at {appointment.DateTime:yyyy-MM-dd HH:mm}.");
    }
}
