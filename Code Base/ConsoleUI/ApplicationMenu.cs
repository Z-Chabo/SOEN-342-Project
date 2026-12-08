using System;
using System.Globalization;
using System.Linq;

public partial class Program
{
    private static void RunMenu(UserAccount user, AvailabilityService availabilityService,
        AppointmentService appointmentService, PatientService patientService,
        AppointmentExportService exportService, AuthenticationService authentication,
        WaitlistService waitlistService, ReferralService referralService, ResourceService resourceService)
    {
        AuditService.SetCurrentUser(user.Id);
        Console.WriteLine($"Signed in as {user.FullName} ({DisplayRole(user.Role)}).");
        while (true)
        {
            PrintRoleMenu(user.Role);
            string? choice = Console.ReadLine()?.Trim();
            if (choice == "0" || choice is null) { AuditService.SetCurrentUser(null); return; }
            if (user.Role == UserRole.Patient)
            {
                switch (choice)
                {
                    case "1": RunAction(() => BookAppointment(availabilityService, appointmentService,
                        patientService, waitlistService, user, referralService)); break;
                    case "2": RunAction(() => ShowAllAvailability(availabilityService)); break;
                    case "3": RunAction(() => ReschedulePatientAppointment(availabilityService,
                        appointmentService, user)); break;
                    case "4": RunAction(() => ShowPatientAppointments(appointmentService, availabilityService, user)); break;
                    case "5": RunAction(() => CalendarExportConsole.ExportForPatient(exportService,
                        user.PatientId ?? throw new InvalidOperationException("This patient account is not linked to a patient record."))); break;
                    case "6": RunAction(() => ShowPatientProfile(patientService, user)); break;
                    case "7": RunAction(() => ShowPatientReferrals(referralService, user.PatientId ?? 0, availabilityService)); break;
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
                    case "6": RunAction(() => CreateReferral(referralService, patientService,
                        availabilityService, doctor: user)); break;
                    default: Console.WriteLine("Choose an option shown for your role."); break;
                }
                continue;
            }
            switch (choice)
            {
                case "1":
                    RunAction(() => BookAppointment(availabilityService, appointmentService, patientService, waitlistService, referrals: referralService));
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
                case "18": RunAction(() => ManageResources(resourceService, appointmentService, availabilityService)); break;
                case "16": RunAction(() => CreateReferral(referralService, patientService, availabilityService, externalOnly: true)); break;
                case "17": RunAction(() => ViewAndUpdateReferrals(referralService, patientService, availabilityService)); break;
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
            Console.WriteLine("  1. Book an appointment for myself\n  2. Search for availability\n  3. Reschedule an appointment\n  4. View my appointments\n  5. Export my appointments to iCalendar\n  6. View my patient information\n  7. View my referrals\n  0. Log out\n");
            Console.Write("Choose an option: ");
            return;
        }
        if (role == UserRole.Doctor)
        {
            Console.WriteLine("  1. View my appointments\n  2. Finalize an appointment\n  3. View my availabilities\n  4. Export my calendar\n  5. View patient files\n  6. Issue referral\n  0. Log out\n");
            Console.WriteLine("Ask clinic staff to add or remove availabilities.\n");
            Console.Write("Choose an option: ");
            return;
        }
        Console.WriteLine("  1. Book an appointment\n  2. Search for availability\n  3. Cancel an appointment\n  4. Reschedule an appointment\n  5. Create availability\n  6. Import availability from CSV\n  7. Export availability to CSV\n  8. Register a patient\n  9. Find or list patients\n  10. Export appointments to iCalendar\n  11. List user accounts\n  12. View waitlist\n  13. Change waitlist order\n  14. Remove waitlist entry\n  15. Register patient arrival\n  16. Record external referral\n  17. View/update referrals\n  18. Manage resources\n  0. Log out\n");
        Console.Write("Choose an option: ");
    }
}
