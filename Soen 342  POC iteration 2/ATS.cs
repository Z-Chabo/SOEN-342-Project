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
        var authenticationService = new AuthenticationService(new UserGateway(databaseConnection), patientService,
            professionalMapper);
        Console.WriteLine("Welcome to Appointment Management.");

        while (true)
        {
            UserAccount? currentUser = Authenticate(authenticationService);
            if (currentUser is null) return;
            RunMenu(currentUser, availabilityService, appointmentService, patientService,
                exportService, authenticationService);
        }
    }

    private static UserAccount? Authenticate(AuthenticationService authentication)
    {
        while (true)
        {
            Console.WriteLine("\n1. Log in\n2. Register\n0. Exit");
            string choice = ReadRequired("Choose an option: ");
            if (choice == "0") return null;
            if (choice == "2")
            {
                try
                {
                    UserRole role = ReadRole();
                    int? professionalId = null;
                    PatientRegistrationData? patientDetails = null;
                    int? existingPatientId = null;
                    string fullName;
                    if (role == UserRole.Doctor)
                    {
                        var professionals = authentication.ListProfessionals();
                        Console.WriteLine("Doctor account setup: enter an existing Professional ID from this list, or type N to create a new professional record.");
                        foreach (var professional in professionals)
                            Console.WriteLine($"Professional ID: {professional.Id} | {professional.Title} {professional.FirstName} {professional.LastName} ({professional.Specialty})");
                        Console.Write("Professional ID or N for a new record: ");
                        string professionalChoice = Console.ReadLine()?.Trim() ?? throw new OperationCanceledException();
                        MedicalProfessional linkedProfessional;
                        if (string.Equals(professionalChoice, "N", StringComparison.OrdinalIgnoreCase))
                        {
                            Console.WriteLine("Enter the information for your new doctor/professional record.");
                            linkedProfessional = authentication.CreateProfessional(
                                ReadRequired("First name: "), ReadRequired("Last name: "),
                                ReadRequired("Professional title (e.g. Dr.): "),
                                ReadRequired("Specialty: "));
                        }
                        else
                        {
                            while (true)
                            {
                                if (int.TryParse(professionalChoice, out int selectedId) && selectedId > 0)
                                {
                                    MedicalProfessional? selectedProfessional = authentication.FindProfessionalById(selectedId);
                                    if (selectedProfessional is not null)
                                    {
                                        linkedProfessional = selectedProfessional;
                                        break;
                                    }
                                }
                                Console.WriteLine("Enter one of the listed Professional IDs, or N to create a new record.");
                                professionalChoice = ReadRequired("Professional ID or N: ");
                                if (string.Equals(professionalChoice, "N", StringComparison.OrdinalIgnoreCase))
                                {
                                    linkedProfessional = authentication.CreateProfessional(
                                        ReadRequired("First name: "), ReadRequired("Last name: "),
                                        ReadRequired("Professional title (e.g. Dr.): "),
                                        ReadRequired("Specialty: "));
                                    break;
                                }
                            }
                        }
                        professionalId = linkedProfessional.Id;
                        fullName = $"{linkedProfessional.FirstName} {linkedProfessional.LastName}";
                    }
                    else if (role == UserRole.Patient)
                    {
                        Console.WriteLine("Enter your RAMQ or private insurance number. If it matches an existing patient record without an account, that record will be linked.");
                        Console.WriteLine("An insurance number already linked to another account cannot be registered again.");
                        string verificationType;
                        while (true)
                        {
                            verificationType = ReadRequired("Number type (1 = RAMQ, 2 = private insurance, 3 = no number): ");
                            if (verificationType is "1" or "2" or "3") break;
                            Console.WriteLine("Choose 1, 2, or 3.");
                        }

                        string? insuranceNumber = verificationType == "3" ? null :
                            ReadRequired(verificationType == "1" ? "RAMQ number: " : "Private insurance number: ");
                        Patient? matchingPatient = verificationType == "1"
                            ? authentication.FindPatientByRamqNumber(insuranceNumber!)
                            : null;
                        if (verificationType == "2")
                            matchingPatient = authentication.FindPatientByInsuranceNumber(insuranceNumber!);
                        if (matchingPatient is not null)
                        {
                            if (authentication.HasPatientAccount(matchingPatient.Id))
                                throw new ArgumentException("That insurance number is already linked to an account. You cannot register another account with it.");
                            existingPatientId = matchingPatient.Id;
                            fullName = matchingPatient.Name;
                            Console.WriteLine($"Found patient record {matchingPatient.Id} for {matchingPatient.Name}. Your account will link to this record.");
                        }
                        else
                        {
                            if (insuranceNumber is not null)
                                Console.WriteLine("No existing patient record matched that number. Enter the details for a new patient profile.");
                            string firstName = ReadRequired("First name: ");
                            string lastName = ReadRequired("Last name: ");
                            DateTime dateOfBirth = ReadDate("Date of birth");
                            string phone = ReadRequired("Phone number: ");
                            string? ramq = verificationType == "1" ? insuranceNumber :
                                ReadOptional("RAMQ number (optional): ");
                            string? privateInsuranceNumber = verificationType == "2" ? insuranceNumber :
                                ReadOptional("Private insurance number (optional): ");
                            patientDetails = new PatientRegistrationData(firstName, lastName,
                                dateOfBirth, phone, ramq, privateInsuranceNumber);
                            fullName = $"{firstName.Trim()} {lastName.Trim()}";
                        }
                    }
                    else
                    {
                        fullName = ReadRequired("Full name: ");
                    }
                    string username = ReadRequired("Username: ");
                    string password = ReadRequired("Password: ");
                    UserAccount created = authentication.Register(fullName, username, password, role,
                        professionalId, patientDetails, existingPatientId);
                    Console.WriteLine($"Registered {created.FullName} (User ID {created.Id}, {DisplayRole(created.Role)}" +
                        (created.PatientId is int linkedPatientId ? $", linked Patient ID {linkedPatientId})." : ")."));
                    return created;
                }
                catch (ArgumentException error) { Console.WriteLine(error.Message); }
                continue;
            }
            if (choice == "1")
            {
                string username = ReadRequired("Username: ");
                string password = ReadRequired("Password: ");
                UserAccount? user = authentication.Login(username, password);
                if (user is not null) return user;
                Console.WriteLine("Invalid username or password.");
                continue;
            }
            Console.WriteLine("Choose 1, 2, or 0.");
        }
    }

    private static UserRole ReadRole()
    {
        while (true)
        {
            Console.WriteLine("Role: 1. Doctor  2. Clinic staff  3. Patient");
            switch (ReadRequired("Choose a role: "))
            {
                case "1": return UserRole.Doctor;
                case "2": return UserRole.ClinicStaff;
                case "3": return UserRole.Patient;
                default: Console.WriteLine("Choose 1, 2, or 3."); break;
            }
        }
    }

    private static string DisplayRole(UserRole role) => role switch
    {
        UserRole.ClinicStaff => "Clinic staff",
        _ => role.ToString()
    };

    private static void RunMenu(UserAccount user, AvailabilityService availabilityService,
        AppointmentService appointmentService, PatientService patientService,
        AppointmentExportService exportService, AuthenticationService authentication)
    {
        Console.WriteLine($"Signed in as {user.FullName} ({DisplayRole(user.Role)}).");

        while (true)
        {
            PrintRoleMenu(user.Role);

            string? choice = Console.ReadLine()?.Trim();
            if (choice == "0" || choice is null) return;
            if (user.Role == UserRole.Patient)
            {
                switch (choice)
                {
                    case "1": RunAction(() => BookAppointment(availabilityService, appointmentService,
                        patientService, user)); break;
                    case "2": RunAction(() => ShowAllAvailability(availabilityService)); break;
                    case "3": RunAction(() => ShowPatientAppointments(appointmentService, availabilityService, user)); break;
                    case "4": RunAction(() => CalendarExportConsole.ExportForPatient(exportService,
                        user.PatientId ?? throw new InvalidOperationException("This patient account is not linked to a patient record."))); break;
                    case "5": RunAction(() => ShowPatientProfile(patientService, user)); break;
                    default: Console.WriteLine("Choose an option shown for your role."); break;
                }
                continue;
            }
            if (user.Role == UserRole.Doctor)
            {
                switch (choice)
                {
                    case "1": RunAction(() => ShowDoctorAvailabilities(availabilityService, user)); break;
                    case "2": RunAction(() => ShowDoctorAppointments(appointmentService, availabilityService, user)); break;
                    case "3": RunAction(() => FinalizeAppointment(appointmentService, availabilityService,
                        professionalId: user.ProfessionalId)); break;
                    case "4": RunAction(() => CalendarExportConsole.ExportForProfessional(exportService,
                        user.ProfessionalId ?? throw new InvalidOperationException("This doctor account is not linked to a professional record."))); break;
                    default: Console.WriteLine("Choose an option shown for your role."); break;
                }
                continue;
            }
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
                    foreach (var account in authentication.ListUsers())
                        Console.WriteLine($"ID: {account.Id} | {account.FullName} | {DisplayRole(account.Role)}");
                    break;
                default:
                    Console.WriteLine("Choose an option shown for your role.");
                    break;
            }
        }
    }

    private static void PrintRoleMenu(UserRole role)
    {
        Console.WriteLine($"\n{DisplayRole(role)} menu");
        if (role == UserRole.Patient)
        {
            Console.WriteLine("1. Book an appointment for myself\n2. Search for availability\n3. View my appointments\n4. Export my appointments to iCalendar\n5. View my patient information\n0. Log out");
            Console.Write("Choose an option: ");
            return;
        }
        if (role == UserRole.Doctor)
        {
            Console.WriteLine("1. View my availabilities\n2. View my appointments\n3. Finalize an appointment\n4. Export my calendar\n0. Log out");
            Console.WriteLine("**Ask the admin staff if you would like to add/remove availabilities.**");
            Console.Write("Choose an option: ");
            return;
        }
        Console.WriteLine("1. Book an appointment\n2. Search for availability\n3. Create availability\n4. Import availability from CSV");
        Console.WriteLine("5. Export availability to CSV\n6. Register a patient\n7. Find or list patients\n8. Export appointments to iCalendar");
        Console.WriteLine("9. Cancel an appointment\n10. List user accounts\n0. Log out");
        Console.Write("Choose an option: ");
    }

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

        Console.WriteLine("Your booked appointments:");
        foreach (var appointment in booked)
        {
            var professional = availability.FindProfessionalById(appointment.ProfessionalId);
            string with = professional is null
                ? $"Professional ID {appointment.ProfessionalId}"
                : $"{professional.Title} {professional.FirstName} {professional.LastName}";
            Console.WriteLine($"Appointment ID: {appointment.Id} | With: {with} | " +
                $"{appointment.DateTime:yyyy-MM-dd HH:mm} - {appointment.End:HH:mm} | " +
                $"{(appointment.Method == BookingMethod.ByPhone ? "By phone" : "In person")}");
        }
    }

    private static void ShowPatientProfile(PatientService patients, UserAccount user)
    {
        if (user.PatientId is not int patientId)
            throw new InvalidOperationException("This account is not linked to a patient record.");
        Patient patient = patients.FindById(patientId)
            ?? throw new InvalidOperationException("The linked patient record could not be found.");
        Console.WriteLine($"Patient ID: {patient.Id}");
        Console.WriteLine($"Name: {patient.FirstName} {patient.LastName}");
        Console.WriteLine($"Date of birth: {patient.DateOfBirth:yyyy-MM-dd}");
        Console.WriteLine($"Phone number: {patient.PhoneNumber}");
        Console.WriteLine($"RAMQ number: {patient.RamqNumber ?? "Not provided"}");
        Console.WriteLine($"Private insurance number: {patient.InsuranceNumber ?? "Not provided"}");
    }

    private static void ShowDoctorAvailabilities(AvailabilityService availability, UserAccount user)
    {
        if (user.ProfessionalId is not int professionalId)
            throw new InvalidOperationException("This doctor account is not linked to a professional record.");
        var professional = availability.FindProfessionalById(professionalId);
        var slots = availability.GetAvailabilitiesForProfessional(professionalId);
        if (slots.Count == 0)
        {
            Console.WriteLine("You have no availabilities.");
            return;
        }

        string name = professional is null ? user.FullName :
            $"{professional.Title} {professional.FirstName} {professional.LastName}";
        Console.WriteLine($"Your upcoming availabilities ({name}):");
        bool found = false;
        foreach (DateTime date in slots.Select(slot => slot.Start.Date).Distinct().OrderBy(date => date))
        {
            var availableStarts = availability.SearchAvailability(professionalId, date).ToHashSet();
            foreach (var slot in slots.Where(slot => slot.Start.Date == date && availableStarts.Contains(slot.Start)))
            {
                Console.WriteLine($"{slot.Start:yyyy-MM-dd HH:mm} - {slot.End:HH:mm}");
                found = true;
            }
        }
        if (!found) Console.WriteLine("You have no future unbooked availabilities.");
    }

    private static void ShowDoctorAppointments(AppointmentService appointments,
        AvailabilityService availability, UserAccount user)
    {
        if (user.ProfessionalId is not int professionalId)
            throw new InvalidOperationException("This doctor account is not linked to a professional record.");
        var booked = appointments.GetAppointmentsForProfessional(professionalId)
            .Where(appointment => appointment.Status == AppointmentStatus.Booked).ToArray();
        if (booked.Length == 0)
        {
            Console.WriteLine("You have no booked appointments.");
            return;
        }
        var professional = availability.FindProfessionalById(professionalId);
        string doctorName = professional is null ? user.FullName :
            $"{professional.Title} {professional.FirstName} {professional.LastName}";
        Console.WriteLine($"Booked appointments for {doctorName}:");
        foreach (var appointment in booked)
            Console.WriteLine($"Appointment ID: {appointment.Id} | Patient: {appointment.Patient.Name} | " +
                $"{appointment.DateTime:yyyy-MM-dd HH:mm} - {appointment.End:HH:mm} | " +
                $"{(appointment.Method == BookingMethod.ByPhone ? "By phone" : "In person")}");
    }

    private static void FinalizeAppointment(AppointmentService service, AvailabilityService availability,
        string? doctorName = null, int? professionalId = null)
    {
        var doctors = professionalId is int linkedId
            ? new[] { availability.FindProfessionalById(linkedId) }.Where(p => p is not null).Cast<MedicalProfessional>().ToArray()
            : availability.SearchProfessionalsByName(doctorName ?? ReadRequired("Doctor name: "));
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
        int selectedProfessionalId = doctors[choice - 1].Id;

        while (true)
        {
            var appointments = service.GetAppointmentsForProfessional(selectedProfessionalId)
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
            if (!int.TryParse(input, out int appointmentId) || appointmentId <= 0)
            {
                Console.WriteLine("Enter a positive numeric appointment ID.");
                continue;
            }
            if (!appointments.Any(a => a.Id == appointmentId))
            {
                Console.WriteLine("Select a booked appointment from this doctor's list.");
                continue;
            }
            Console.Write("Additional notes (blank if none): ");
            string? notes = Console.ReadLine();
            if (notes is null) return;
            service.FinalizeAppointment(appointmentId, notes);
            Console.WriteLine($"Appointment {appointmentId} finalized and marked Completed.");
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

    private static string? ReadOptional(string prompt)
    {
        Console.Write(prompt);
        string? value = Console.ReadLine();
        if (value is null) throw new OperationCanceledException();
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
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
        string firstName = ReadRequired("First name: ");
        string lastName = ReadRequired("Last name: ");
        DateTime dateOfBirth = ReadDate("Date of birth");
        string phone = ReadRequired("Phone number: ");
        string? ramq = ReadOptional("RAMQ number (optional): ");
        string? insuranceNumber = ReadOptional("Private insurance number (optional): ");
        var patient = patients.RegisterPatient(new PatientRegistrationData(firstName, lastName,
            dateOfBirth, phone, ramq, insuranceNumber));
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
        AppointmentService appointments, PatientService patients, UserAccount? patientAccount = null)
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
        var professionalSlots = availability.GetAvailabilitiesForProfessional(professionalId);
        Console.WriteLine("This professional's upcoming available slots:");
        bool hasUpcomingSlot = false;
        foreach (DateTime availableDate in professionalSlots.Select(slot => slot.Start.Date)
            .Distinct().OrderBy(date => date))
        {
            var availableStarts = availability.SearchAvailability(professionalId, availableDate).ToHashSet();
            foreach (var slot in professionalSlots.Where(slot => slot.Start.Date == availableDate &&
                         availableStarts.Contains(slot.Start)))
            {
                Console.WriteLine($"  {slot.Start:yyyy-MM-dd HH:mm} - {slot.End:HH:mm}");
                hasUpcomingSlot = true;
            }
        }
        if (!hasUpcomingSlot)
        {
            Console.WriteLine("This professional has no upcoming available slots.");
            return;
        }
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
        Patient? patient = patientAccount?.PatientId is int patientIdForAccount
            ? patients.FindById(patientIdForAccount)
            : null;
        if (patientAccount is not null && patient is null)
            throw new InvalidOperationException("This patient account is not linked to a patient record.");
        if (patientAccount is null)
        {
            var registeredPatients = patients.SearchByName("");
            if (registeredPatients.Count == 0)
            {
                Console.WriteLine("There are no registered patients yet. Return to the menu and choose 'Register a patient' first.");
                return;
            }
            Console.WriteLine("Select a patient by entering the Patient ID shown below:");
            foreach (var registeredPatient in registeredPatients)
                Console.WriteLine($"Patient ID: {registeredPatient.Id} | {registeredPatient.Name}");
            Console.WriteLine("Enter 0 to cancel booking and return to the menu.");
            while (patient is null)
            {
                Console.Write("Patient ID (or 0 to return): ");
                string? input = Console.ReadLine()?.Trim();
                if (input is null || input == "0") return;
                if (!int.TryParse(input, out int patientId) || patientId <= 0)
                {
                    Console.WriteLine("Enter one of the Patient IDs listed above, or 0 to return.");
                    continue;
                }
                patient = patients.FindById(patientId);
                if (patient is null) Console.WriteLine("That ID is not in the registered patient list. Enter a listed Patient ID, or 0 to return.");
            }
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
            patient ?? throw new InvalidOperationException("Select a registered patient."), professionalId, slots[selection - 1],
            method == "1" ? BookingMethod.InClinic : BookingMethod.ByPhone, referralType);
        Console.WriteLine($"Appointment {appointment.Id} booked for {appointment.Patient.Name} at {appointment.DateTime:yyyy-MM-dd HH:mm}.");
    }
}
