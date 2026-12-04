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
        var waitlistMapper = new WaitlistMapper(new WaitlistGateway(databaseConnection), patientMapper);
        WaitlistService waitlistService = new(availabilityService, waitlistMapper);
        AppointmentExportService exportService = new(availabilityService, new IcalNetExportGateway());
        var authenticationService = new AuthenticationService(new UserGateway(databaseConnection), patientService,
            professionalMapper);
        Console.WriteLine("\n=== Appointment Management ===\n");

        while (true)
        {
            UserAccount? currentUser = Authenticate(authenticationService);
            if (currentUser is null) return;
            RunMenu(currentUser, availabilityService, appointmentService, patientService,
                exportService, authenticationService, waitlistService);
        }
    }

    private static UserAccount? Authenticate(AuthenticationService authentication)
    {
        while (true)
        {
            Console.WriteLine("\n--- Welcome ---\n\n1. Log in\n2. Register\n0. Exit\n");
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
                        Console.WriteLine("\n--- Doctor account setup ---\n\nChoose an existing professional or create a new record.\n");
                        foreach (var professional in professionals)
                            Console.WriteLine($"  ID: {professional.Id}  |  {professional.Title} {professional.FirstName} {professional.LastName}  |  {professional.Specialty}");
                        Console.Write("\nProfessional ID or N for a new record: ");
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
                        Console.WriteLine("\n--- Patient account setup ---\n\nEnter your RAMQ or private insurance number. If it matches an existing patient record without an account, that record will be linked.");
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
        AppointmentExportService exportService, AuthenticationService authentication,
        WaitlistService waitlistService)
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
                        patientService, waitlistService, user)); break;
                    case "2": RunAction(() => ShowAllAvailability(availabilityService)); break;
                    case "3": RunAction(() => ReschedulePatientAppointment(availabilityService,
                        appointmentService, user)); break;
                    case "4": RunAction(() => ShowPatientAppointments(appointmentService, availabilityService, user)); break;
                    case "5": RunAction(() => CalendarExportConsole.ExportForPatient(exportService,
                        user.PatientId ?? throw new InvalidOperationException("This patient account is not linked to a patient record."))); break;
                    case "6": RunAction(() => ShowPatientProfile(patientService, user)); break;
                    default: Console.WriteLine("Choose an option shown for your role."); break;
                }
                continue;
            }
            if (user.Role == UserRole.Doctor)
            {
                switch (choice)
                {
                    case "1": RunAction(() => ShowDoctorAppointments(appointmentService, availabilityService, user)); break;
                    case "2": RunAction(() => FinalizeAppointment(appointmentService, availabilityService,
                        professionalId: user.ProfessionalId)); break;
                    case "3": RunAction(() => ShowDoctorAvailabilities(availabilityService, user)); break;
                    case "4": RunAction(() => CalendarExportConsole.ExportForProfessional(exportService,
                        user.ProfessionalId ?? throw new InvalidOperationException("This doctor account is not linked to a professional record."))); break;
                    case "5": RunAction(() => ViewPatientFiles(appointmentService, patientService,
                        availabilityService, user)); break;
                    default: Console.WriteLine("Choose an option shown for your role."); break;
                }
                continue;
            }
            switch (choice)
            {
                case "1":
                    RunAction(() => BookAppointment(availabilityService, appointmentService, patientService, waitlistService));
                    break;
                case "2":
                    RunAction(() => ShowAllAvailability(availabilityService));
                    break;
                case "3":
                    RunAction(() => CancelAppointment(appointmentService));
                    break;
                case "4":
                    RunAction(() => RescheduleAdminAppointment(availabilityService,
                        appointmentService, patientService));
                    break;
                case "5":
                    RunAction(() => ChooseAvailabilityType(availabilityService));
                    break;
                case "6":
                    CsvImport.importFromCSV(availabilityService);
                    break;
                case "7":
                    CsvExport.exportToCSV(availabilityService);
                    break;
                case "8":
                    RunAction(() => RegisterPatient(patientService));
                    break;
                case "9":
                    RunAction(() => ShowPatients(patientService));
                    break;
                case "10":
                    RunAction(() => CalendarExportConsole.Export(exportService));
                    break;
                case "11":
                    Console.WriteLine("\n--- User accounts ---\n");
                    foreach (var account in authentication.ListUsers())
                        Console.WriteLine($"  ID: {account.Id}  |  {account.FullName}  |  {DisplayRole(account.Role)}");
                    break;
                case "12":
                    RunAction(() => ShowWaitlist(waitlistService, availabilityService));
                    break;
                case "13":
                    RunAction(() => ChangeWaitlistPosition(waitlistService, availabilityService));
                    break;
                case "14":
                    RunAction(() => RemoveWaitlistEntry(waitlistService));
                    break;
                case "15":
                    RunAction(() => RegisterPatientArrival(appointmentService, availabilityService));
                    break;
                default:
                    Console.WriteLine("Choose an option shown for your role.");
                    break;
            }
        }
    }

    private static void PrintRoleMenu(UserRole role)
    {
        Console.WriteLine($"\n--- {DisplayRole(role)} menu ---\n");
        if (role == UserRole.Patient)
        {
            Console.WriteLine("  1. Book an appointment for myself\n  2. Search for availability\n  3. Reschedule an appointment\n  4. View my appointments\n  5. Export my appointments to iCalendar\n  6. View my patient information\n  0. Log out\n");
            Console.Write("Choose an option: ");
            return;
        }
        if (role == UserRole.Doctor)
        {
            Console.WriteLine("  1. View my appointments\n  2. Finalize an appointment\n  3. View my availabilities\n  4. Export my calendar\n  5. View patient files\n  0. Log out\n");
            Console.WriteLine("Ask clinic staff to add or remove availabilities.\n");
            Console.Write("Choose an option: ");
            return;
        }
        Console.WriteLine("  1. Book an appointment\n  2. Search for availability\n  3. Cancel an appointment\n  4. Reschedule an appointment\n  5. Create availability\n  6. Import availability from CSV\n  7. Export availability to CSV\n  8. Register a patient\n  9. Find or list patients\n  10. Export appointments to iCalendar\n  11. List user accounts\n  12. View waitlist\n  13. Change waitlist order\n  14. Remove waitlist entry\n  15. Register patient arrival\n  0. Log out\n");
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

        Console.WriteLine("\n--- Your booked appointments ---\n");
        foreach (var appointment in booked)
        {
            var professional = availability.FindProfessionalById(appointment.ProfessionalId);
            string with = professional is null
                ? $"Professional ID {appointment.ProfessionalId}"
                : $"{professional.Title} {professional.FirstName} {professional.LastName}";
            Console.WriteLine($"  ID: {appointment.Id}  |  With: {with}  |  " +
                $"{appointment.DateTime:yyyy-MM-dd HH:mm} - {appointment.End:HH:mm}");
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
        Console.WriteLine($"  Private insurance number:   {patient.InsuranceNumber ?? "Not provided"}\n");
    }

    private static void CancelAppointment(AppointmentService appointments)
    {
        Console.WriteLine("\n--- Cancel an appointment ---\n");
        while (true)
        {
            try
            {
                int id = int.Parse(ReadRequired("Appointment ID to cancel: "));
                appointments.CancelAppointment(id);
                Console.WriteLine($"\nAppointment {id} cancelled.\n");
                return;
            }
            catch (FormatException) { Console.WriteLine("Enter a numeric appointment ID.\n"); }
            catch (OverflowException) { Console.WriteLine("Enter a numeric appointment ID in the valid range.\n"); }
            catch (ArgumentException error) { Console.WriteLine(error.Message + " Try again.\n"); }
        }
    }

    private static void RegisterPatientArrival(AppointmentService appointments,
        AvailabilityService availability)
    {
        DateTime today = DateTime.Today;
        Appointment[] todaysAppointments = appointments.GetAppointmentsForDate(today);
        Console.WriteLine($"\n--- Appointments for {today:yyyy-MM-dd} ---\n");
        if (todaysAppointments.Length == 0)
        {
            Console.WriteLine("There are no booked appointments today.\n");
            return;
        }

        for (int index = 0; index < todaysAppointments.Length; index++)
        {
            Appointment appointment = todaysAppointments[index];
            var professional = availability.FindProfessionalById(appointment.ProfessionalId);
            string clinician = professional is null ? $"Professional ID {appointment.ProfessionalId}" :
                $"{professional.Title} {professional.FirstName} {professional.LastName}";
            string arrival = appointment.Arrived
                ? $"Arrived at {appointment.ArrivalTime:HH:mm}"
                : "Not arrived";
            Console.WriteLine($"  {index + 1}. {appointment.Patient.Name}  |  " +
                $"{appointment.DateTime:HH:mm}  |  {clinician}  |  {arrival}");
        }

        int selection;
        while (true)
        {
            if (int.TryParse(ReadRequired("Select an appointment number (0 to cancel): "), out selection)
                && selection >= 0 && selection <= todaysAppointments.Length) break;
            Console.WriteLine($"Enter a number from 0 to {todaysAppointments.Length}.");
        }
        if (selection == 0 || selection > todaysAppointments.Length) return;
        Appointment selected = todaysAppointments[selection - 1];
        if (selected.Arrived)
        {
            Console.WriteLine("Arrival has already been recorded for this appointment.\n");
            return;
        }

        Console.WriteLine($"Register {selected.Patient.Name} as arrived for the {selected.DateTime:HH:mm} appointment?");
        if (!string.Equals(ReadRequired("Confirm (y/n): "), "y", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("Arrival was not recorded.\n");
            return;
        }

        Appointment arrivedAppointment = appointments.RegisterArrival(selected.Id);
        Console.WriteLine($"Arrival recorded at {arrivedAppointment.ArrivalTime:HH:mm}.\n");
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
        Console.WriteLine($"\n--- Your upcoming availabilities ({name}) ---\n");
        bool found = false;
        foreach (DateTime date in slots.Select(slot => slot.Start.Date).Distinct().OrderBy(date => date))
        {
            var availableStarts = availability.SearchAvailability(professionalId, date).ToHashSet();
            foreach (var slot in slots.Where(slot => slot.Start.Date == date && availableStarts.Contains(slot.Start)))
            {
                Console.WriteLine($"  {slot.Start:yyyy-MM-dd HH:mm} - {slot.End:HH:mm}");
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
        Console.WriteLine($"\n--- Booked appointments for {doctorName} ---\n");
        foreach (var appointment in booked)
            Console.WriteLine($"  ID: {appointment.Id}  |  Patient: {appointment.Patient.Name}  |  " +
                $"{appointment.DateTime:yyyy-MM-dd HH:mm} - {appointment.End:HH:mm}");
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
        Console.WriteLine("\nSelect a professional:\n");
        for (int i = 0; i < doctors.Length; i++)
            Console.WriteLine($"  {i + 1}. {doctors[i].FirstName} {doctors[i].LastName}  |  {doctors[i].Specialty}  |  ID: {doctors[i].Id}");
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
            Console.WriteLine("\n--- Appointments to finalize ---\n");
            foreach (var appointment in appointments)
                Console.WriteLine($"  ID: {appointment.Id}  |  {appointment.Patient.Name}  |  {appointment.DateTime:yyyy-MM-dd HH:mm} - {appointment.End:HH:mm}  |  {appointment.Status}");
            Console.Write("\nAppointment ID to finalize (blank to list again, 0 to return): ");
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
            Console.WriteLine("\nEnter consultation details. Leave a field blank if it does not apply.\n");
            string? observations = ReadConsultationField("Observations");
            string? diagnosis = ReadConsultationField("Diagnoses");
            string? treatment = ReadConsultationField("Treatment recommendations");
            string? followUp = ReadConsultationField("Follow-up requirements");
            string? notes = ReadConsultationField("Additional notes");
            service.FinalizeAppointment(appointmentId, observations, diagnosis, treatment, followUp, notes);
            Console.WriteLine($"\nAppointment {appointmentId} finalized and marked Completed.\nConsultation details were saved with the appointment.\n");
            return;
        }
    }

    private static void ViewPatientFiles(AppointmentService appointments, PatientService patients,
        AvailabilityService availability, UserAccount doctor)
    {
        if (doctor.Role != UserRole.Doctor || doctor.ProfessionalId is not int professionalId ||
            availability.FindProfessionalById(professionalId) is null)
            throw new InvalidOperationException("Only a doctor linked to a professional record can view patient files.");

        Console.WriteLine("\n--- View patient files ---\n");
        Console.Write("Search patient by name (partial name is okay): ");
        string? search = Console.ReadLine();
        if (search is null) throw new OperationCanceledException();
        var matches = patients.SearchByName(search);
        if (matches.Count == 0)
        {
            Console.WriteLine("\nNo matching patients found.\n");
            return;
        }

        Console.WriteLine("\nMatching patients:\n");
        foreach (var patient in matches)
            Console.WriteLine($"  Patient ID: {patient.Id}  |  {patient.Name}");
        Console.WriteLine("\nEnter 0 to return.\n");
        Patient? selectedPatient = null;
        while (selectedPatient is null)
        {
            Console.Write("Patient ID to open: ");
            string? input = Console.ReadLine()?.Trim();
            if (input is null || input == "0") return;
            if (int.TryParse(input, out int patientId))
                selectedPatient = matches.FirstOrDefault(patient => patient.Id == patientId);
            if (selectedPatient is null) Console.WriteLine("Enter a Patient ID from the list, or 0 to return.");
        }

        var completed = appointments.GetAppointmentsForPatient(selectedPatient.Id)
            .Where(appointment => appointment.Status == AppointmentStatus.Completed)
            .OrderByDescending(appointment => appointment.DateTime).ToArray();
        if (completed.Length == 0)
        {
            Console.WriteLine($"\nNo completed appointments found for {selectedPatient.Name}.\n");
            return;
        }

        Console.WriteLine($"\n--- Completed appointments for {selectedPatient.Name} ---\n");
        foreach (var appointment in completed)
        {
            var professional = availability.FindProfessionalById(appointment.ProfessionalId);
            string clinician = professional is null ? $"Professional ID {appointment.ProfessionalId}" :
                $"{professional.Title} {professional.FirstName} {professional.LastName}";
            Console.WriteLine($"  Appointment ID: {appointment.Id}  |  {appointment.DateTime:yyyy-MM-dd HH:mm}  |  {clinician}");
        }

        while (true)
        {
            Console.Write("\nAppointment ID to open (0 to return): ");
            string? input = Console.ReadLine()?.Trim();
            if (input is null || input == "0") return;
            if (!int.TryParse(input, out int appointmentId))
            {
                Console.WriteLine("Enter a numeric appointment ID from the list.");
                continue;
            }
            var selected = completed.FirstOrDefault(appointment => appointment.Id == appointmentId);
            if (selected is null)
            {
                Console.WriteLine("Choose a completed appointment from this patient's list.");
                continue;
            }

            Console.WriteLine($"\n--- Consultation notes for appointment {selected.Id} ---\n");
            PrintClinicalField("Observations", selected.Observations);
            PrintClinicalField("Diagnoses", selected.Diagnosis);
            PrintClinicalField("Treatment recommendations", selected.TreatmentRecommendations);
            PrintClinicalField("Follow-up requirements", selected.FollowUpRequirements);
            PrintClinicalField("Additional notes", selected.AdditionalNotes);
            Console.WriteLine();
            return;
        }
    }

    private static void PrintClinicalField(string label, string? value) =>
        Console.WriteLine($"{label}:\n  {(string.IsNullOrWhiteSpace(value) ? "Not recorded" : value)}\n");

    private static string? ReadConsultationField(string label)
    {
        Console.Write($"{label}: ");
        string? value = Console.ReadLine();
        if (value is null) throw new OperationCanceledException();
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static bool HasAvailability(AvailabilityService service)
    {
        if (service.State.Availabilities.Count > 0) return true;
        Console.WriteLine("No future availability is currently listed.");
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
        Console.WriteLine("\n--- Create availability ---\n");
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
        Console.WriteLine("\n--- Create a repeating schedule ---\n");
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
        Console.WriteLine($"\nCreated {slots.Count} availability slots:\n");
        foreach (var slot in slots)
            Console.WriteLine($"  {slot.Start:yyyy-MM-dd HH:mm} - {slot.End:HH:mm}");
        Console.WriteLine();
    }

    private static void CreateAvailability(AvailabilityService service)
    {
        Console.WriteLine("\n--- Create an availability slot ---\n");
        string firstName = ReadRequired("Professional first name: ");
        string lastName = ReadRequired("Professional last name: ");
        string title = ReadRequired("Title: ");
        string specialty = ReadRequired("Specialty: ");
        DateTime date = ReadDate();
        TimeSpan start = ReadTime("Start time");
        TimeSpan end = ReadTime("End time");
        service.ImportAvailability(firstName, lastName, title, specialty, date.Add(start), date.Add(end));
        Console.WriteLine("\nAvailability created.\n");
    }

    private static void ShowAllAvailability(AvailabilityService service)
    {
        if (!HasAvailability(service)) return;

        Console.WriteLine("\n--- Future availability by professional ---\n");
        foreach (var group in service.GetAllAvailabilities()
            .GroupBy(item => item.Slot.ProfessionalId).OrderBy(group => group.Key))
        {
            var professional = group.First().Professional;
            Console.WriteLine(professional is null
                ? $"\n  Professional ID: {group.Key}"
                : $"\n  {professional.Title} {professional.FirstName} {professional.LastName} ({professional.Specialty}) — ID: {group.Key}");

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
            Console.WriteLine();
        }
    }

    private static void RegisterPatient(PatientService patients)
    {
        Console.WriteLine("\n--- Register a patient ---\n");
        string firstName = ReadRequired("First name: ");
        string lastName = ReadRequired("Last name: ");
        DateTime dateOfBirth = ReadDate("Date of birth");
        string phone = ReadRequired("Phone number: ");
        string? ramq = ReadOptional("RAMQ number (optional): ");
        string? insuranceNumber = ReadOptional("Private insurance number (optional): ");
        var patient = patients.RegisterPatient(new PatientRegistrationData(firstName, lastName,
            dateOfBirth, phone, ramq, insuranceNumber));
        Console.WriteLine($"\nPatient registered.\nName: {patient.Name}\nPatient ID: {patient.Id}\n");
    }

    private static void ShowPatients(PatientService patients)
    {
        Console.WriteLine("\n--- Find or list patients ---\n");
        Console.Write("Search patient name (leave blank to list all): ");
        string? search = Console.ReadLine();
        if (search is null) throw new OperationCanceledException();
        var matches = patients.SearchByName(search);
        if (matches.Count == 0) Console.WriteLine("\nNo matching registered patients.\n");
        else Console.WriteLine("\n--- Matching patients ---\n");
        foreach (var patient in matches)
            Console.WriteLine($"  ID: {patient.Id}  |  {patient.Name}");
    }

    private static void BookAppointment(AvailabilityService availability,
        AppointmentService appointments, PatientService patients, WaitlistService waitlist,
        UserAccount? patientAccount = null)
    {
        Console.WriteLine("\n--- Book an appointment ---\n");
        Patient? patient = SelectPatient(patients, patientAccount);
        if (patient is null) return;
        if (!TrySelectAvailableSlot(availability, out int professionalId, out DateTime requestedTime))
        {
            OfferWaitlist(availability, waitlist, patient);
            return;
        }
        Console.Write("Referral type (blank if none): ");
        string referralType = Console.ReadLine()?.Trim() ?? throw new OperationCanceledException();
        var appointment = appointments.BookAppointment(patient, professionalId, requestedTime, referralType);
        Console.WriteLine($"\nAppointment booked.\nAppointment ID: {appointment.Id}\nPatient: {appointment.Patient.Name}\nTime: {appointment.DateTime:yyyy-MM-dd HH:mm}\n");
    }

    private static bool TrySelectAvailableSlot(AvailabilityService availability,
        out int professionalId, out DateTime requestedTime,
        string heading = "Choose an appointment")
    {
        professionalId = 0;
        requestedTime = default;
        Console.WriteLine($"\n--- {heading} ---\n");
        var professionals = availability.SearchProfessionalsByName("")
            .Select(p => (p.Id, Professional: (MedicalProfessional?)p)).ToList();
        if (professionals.Count == 0)
        {
            Console.WriteLine("No professionals are registered yet.");
            return false;
        }
        Console.WriteLine("Professionals:\n");
        for (int i = 0; i < professionals.Count; i++)
        {
            var (id, professional) = professionals[i];
            Console.WriteLine(professional is null
                ? $"{i + 1}. Professional ID: {id}"
                : $"{i + 1}. {professional.Title} {professional.FirstName} {professional.LastName} ({professional.Specialty}) - ID: {id}");
        }
        Console.WriteLine();
        int professionalOption;
        while (!int.TryParse(ReadRequired("Choose a professional (option number): "), out professionalOption) ||
               professionalOption < 1 || professionalOption > professionals.Count)
            Console.WriteLine("Enter one of the listed option numbers.");
        professionalId = professionals[professionalOption - 1].Id;
        var professionalSlots = availability.GetAvailabilitiesForProfessional(professionalId);
        Console.WriteLine("\nUpcoming available slots for this professional:\n");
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
            return false;
        }
        Console.WriteLine();
        DateTime date = ReadDate();
        var slots = availability.SearchAvailability(professionalId, date);
        if (slots.Count == 0)
        {
            Console.WriteLine("No available slots for this professional on the selected date.");
            return false;
        }
        Console.WriteLine("\nAvailable times on the selected date:\n");
        for (int i = 0; i < slots.Count; i++)
        {
            var slot = availability.State.Availabilities.Single(a =>
                a.ProfessionalId == professionals[professionalOption - 1].Id && a.Start == slots[i]);
            Console.WriteLine($"{i + 1}. {slot.Start:HH:mm} - {slot.End:HH:mm}");
        }
        int selection;
        while (!int.TryParse(ReadRequired("\nChoose a new appointment slot number: "), out selection) || selection < 1 || selection > slots.Count)
            Console.WriteLine("Enter one of the listed slot numbers.");
        requestedTime = slots[selection - 1];
        return true;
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

    private static void OfferWaitlist(AvailabilityService availability, WaitlistService waitlist, Patient patient)
    {
        Console.WriteLine("\nNo suitable appointment slots are available for that request.");
        while (true)
        {
            string answer = ReadRequired("Would you like to join the waitlist? (y/n): ");
            if (answer.Equals("n", StringComparison.OrdinalIgnoreCase)) return;
            if (answer.Equals("y", StringComparison.OrdinalIgnoreCase)) break;
            Console.WriteLine("Enter y or n.");
        }

        Console.WriteLine("\nWhat are you waiting for?\n  1. A specific professional\n  2. A specialty\n  3. Any professional during a date range\n");
        while (true)
        {
            string choice = ReadRequired("Choose a request type: ");
            WaitlistEntry entry;
            if (choice == "1")
            {
                var professionals = availability.SearchProfessionalsByName("");
                if (professionals.Length == 0)
                {
                    Console.WriteLine("No professionals are registered, so a professional-specific request cannot be added.");
                    return;
                }
                Console.WriteLine("\nProfessionals:\n");
                foreach (var professional in professionals)
                    Console.WriteLine($"  ID: {professional.Id}  |  {professional.Title} {professional.FirstName} {professional.LastName}  |  {professional.Specialty}");
                int id;
                while (!int.TryParse(ReadRequired("Professional ID: "), out id) ||
                       !professionals.Any(p => p.Id == id))
                    Console.WriteLine("Enter a Professional ID from the list.");
                entry = waitlist.Add(patient, WaitlistRequestType.Professional, professionalId: id);
            }
            else if (choice == "2")
            {
                string specialty = ReadRequired("Specialty: ");
                entry = waitlist.Add(patient, WaitlistRequestType.Specialty, specialty: specialty);
            }
            else if (choice == "3")
            {
                DateTime start = ReadDate("Start date");
                DateTime end;
                while (true)
                {
                    end = ReadDate("End date");
                    if (end.Date >= start.Date) break;
                    Console.WriteLine("End date must be the same as or later than the start date.");
                }
                entry = waitlist.Add(patient, WaitlistRequestType.DateRange, startDate: start, endDate: end);
            }
            else
            {
                Console.WriteLine("Choose 1, 2, or 3.");
                continue;
            }

            Console.WriteLine($"\nAdded {patient.Name} to the waitlist at position {entry.QueuePosition}.\n");
            return;
        }
    }

    private static void ShowWaitlist(WaitlistService waitlist, AvailabilityService availability)
    {
        var entries = waitlist.GetAll();
        Console.WriteLine("\n--- Waitlist ---\n");
        if (entries.Length == 0)
        {
            Console.WriteLine("The waitlist is empty.\n");
            return;
        }
        foreach (var entry in entries)
        {
            string request = entry.RequestType switch
            {
                WaitlistRequestType.Professional => availability.FindProfessionalById(entry.ProfessionalId!.Value) is { } p
                    ? $"Professional: {p.Title} {p.FirstName} {p.LastName}"
                    : $"Professional ID: {entry.ProfessionalId}",
                WaitlistRequestType.Specialty => $"Specialty: {entry.Specialty}",
                _ => $"Date range: {entry.StartDate:yyyy-MM-dd} to {entry.EndDate:yyyy-MM-dd}"
            };
            Console.WriteLine($"  Position {entry.QueuePosition}  |  Entry ID: {entry.Id}  |  Patient: {entry.Patient.Name}");
            Console.WriteLine($"    Request: {request}\n");
        }
    }

    private static void ChangeWaitlistPosition(WaitlistService waitlist, AvailabilityService availability)
    {
        ShowWaitlist(waitlist, availability);
        var entries = waitlist.GetAll();
        if (entries.Length == 0) return;
        int id = ReadPositiveInteger("Waitlist entry ID to move: ");
        int position = ReadPositiveInteger($"New position (1-{entries.Length}): ");
        waitlist.ChangePriority(id, position);
        Console.WriteLine("\nWaitlist order updated.\n");
    }

    private static void RemoveWaitlistEntry(WaitlistService waitlist)
    {
        var entries = waitlist.GetAll();
        if (entries.Length == 0)
        {
            Console.WriteLine("\nThe waitlist is empty.\n");
            return;
        }
        Console.WriteLine("\n--- Remove a waitlist entry ---\n");
        foreach (var entry in entries)
            Console.WriteLine($"  Position {entry.QueuePosition}  |  Entry ID: {entry.Id}  |  Patient: {entry.Patient.Name}");
        int id = ReadPositiveInteger("Waitlist entry ID to remove: ");
        waitlist.Remove(id);
        Console.WriteLine("\nWaitlist entry removed and queue positions updated.\n");
    }

    private static int ReadPositiveInteger(string prompt)
    {
        while (true)
        {
            if (int.TryParse(ReadRequired(prompt), out int value) && value > 0) return value;
            Console.WriteLine("Enter a positive whole number.");
        }
    }

    private static void ReschedulePatientAppointment(AvailabilityService availability,
        AppointmentService appointments, UserAccount user)
    {
        if (user.PatientId is not int patientId)
            throw new InvalidOperationException("This account is not linked to a patient record.");
        var current = SelectBookedAppointment(appointments.GetAppointmentsForPatient(patientId), "your");
        if (current is null || !TrySelectAvailableSlot(availability, out int professionalId, out DateTime newTime,
            "Choose a replacement appointment")) return;
        var replacement = appointments.RescheduleAppointment(current.Id, professionalId, newTime);
        Console.WriteLine($"\nAppointment {current.Id} was cancelled and replaced.\nNew appointment ID: {replacement.Id}\nNew time: {replacement.DateTime:yyyy-MM-dd HH:mm}\n");
    }

    private static void RescheduleAdminAppointment(AvailabilityService availability,
        AppointmentService appointments, PatientService patients)
    {
        Console.WriteLine("\n--- Reschedule a patient's appointment ---\n");
        Console.WriteLine("First, select the patient whose appointment you want to reschedule.\n");
        Patient? patient = SelectPatient(patients);
        if (patient is null) return;
        Console.WriteLine($"\nSelected patient: {patient.Name}\n");
        var current = SelectBookedAppointment(appointments.GetAppointmentsForPatient(patient.Id), patient.Name + "'s");
        if (current is null || !TrySelectAvailableSlot(availability, out int professionalId, out DateTime newTime,
            "Choose a replacement appointment")) return;
        var replacement = appointments.RescheduleAppointment(current.Id, professionalId, newTime);
        Console.WriteLine($"\nAppointment {current.Id} was cancelled and replaced.\nNew appointment ID: {replacement.Id}\nNew time: {replacement.DateTime:yyyy-MM-dd HH:mm}\n");
    }

    private static Appointment? SelectBookedAppointment(Appointment[] appointments, string owner)
    {
        var booked = appointments.Where(a => a.Status == AppointmentStatus.Booked)
            .OrderBy(a => a.DateTime).ToArray();
        if (booked.Length == 0)
        {
            Console.WriteLine($"There are no booked appointments for {owner} patient record.");
            return null;
        }
        Console.WriteLine("\n--- Select the appointment to reschedule ---\n");
        Console.WriteLine("Enter the appointment ID to cancel and replace with a new appointment:\n");
        foreach (var appointment in booked)
            Console.WriteLine($"  Appointment ID: {appointment.Id}  |  {appointment.DateTime:yyyy-MM-dd HH:mm} - {appointment.End:HH:mm}  |  Professional ID: {appointment.ProfessionalId}");
        while (true)
        {
            Console.Write("\nAppointment ID to cancel (0 to return): ");
            string? input = Console.ReadLine()?.Trim();
            if (input is null || input == "0") return null;
            if (int.TryParse(input, out int id))
            {
                var selected = booked.FirstOrDefault(a => a.Id == id);
                if (selected is not null) return selected;
            }
            Console.WriteLine("Enter one of the listed appointment IDs, or 0 to return.");
        }
    }
}
