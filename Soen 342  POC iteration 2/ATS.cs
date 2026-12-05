using System;

public partial class Program
{
    public static void Main()
    {
        var databaseConnection = new DatabaseConnection();
        new DatabaseInitializer(databaseConnection).Initialize();
        new AuditService(databaseConnection).Activate();

        var patientMapper = new PatientMapper(new PatientGateway(databaseConnection));
        var professionalMapper = new MedicalProfessionalMapper(new MedicalProfessionalGateway(databaseConnection));
        var availabilityMapper = new AvailabilityMapper(new AvailabilityGateway(databaseConnection));
        var clinicLocationMapper = new ClinicLocationMapper(new ClinicLocationGateway(databaseConnection));
        var clinicLocationService = new ClinicLocationService(clinicLocationMapper);
        var appointmentMapper = new AppointmentMapper(new AppointmentGateway(databaseConnection), patientMapper);
        AvailabilityService availabilityService = new(null, professionalMapper, availabilityMapper, clinicLocationService);
        PatientService patientService = new(availabilityService, patientMapper);
        var referralMapper = new ReferralMapper(new ReferralGateway(databaseConnection));
        var referralService = new ReferralService(patientService, availabilityService, referralMapper);
        var resourceService = new ResourceService(new ResourceGateway(databaseConnection), availabilityService);
        AppointmentService appointmentService = new(availabilityService, appointmentMapper, referralService, resourceService);
        var waitlistMapper = new WaitlistMapper(new WaitlistGateway(databaseConnection), patientMapper);
        WaitlistService waitlistService = new(availabilityService, waitlistMapper);
        AppointmentExportService exportService = new(availabilityService, new IcalNetExportGateway(), referrals: referralService);
        var authenticationService = new AuthenticationService(new UserGateway(databaseConnection), patientService,
            professionalMapper);
        Console.WriteLine("\n=== Appointment Management ===\n");

        while (true)
        {
            UserAccount? currentUser = Authenticate(authenticationService);
            if (currentUser is null) return;
            RunMenu(currentUser, availabilityService, appointmentService, patientService,
                exportService, authenticationService, waitlistService, referralService, resourceService);
        }
    }
}
