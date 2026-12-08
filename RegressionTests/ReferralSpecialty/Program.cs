using Microsoft.Data.Sqlite;

internal static partial class ReferralSpecialtyTests
{
    private static int failures;
    private static int checks;
    private static readonly DateTime Day = DateTime.Today.AddDays(2);
    public static void Main()
    {
        Run("Mismatched booking is rejected before reserving anything", f =>
        {
            int referral = f.Referral();
            var error = Reject<InvalidOperationException>(() => f.Book(1, referral));
            Check(error.Message.Contains("Cardiology") && error.Message.Contains("Family Medicine"), "Explain both specialties");
            Check(f.Mapper.FindAll().Count == 0 && f.Appointments.GetAppointmentsForPatient(1).Length == 0, "No appointment was saved or added in memory");
            Check(f.Availability.SearchAvailability(1, Day).Contains(Day.AddHours(9)), "Slot remains available");
            Check(f.Resources.IsFree(f.Resources.GetForClinic(1).First(r => r.Type == ResourceType.ExaminationRoom), Day.AddHours(9), Day.AddHours(10)), "No room reservation leaked");
        });
        Run("Matching referral books and persists with required resources", f =>
        {
            var booked = f.Book(2, f.Referral());
            var saved = f.Mapper.FindById(booked.Id)!;
            Check(saved.ReferralId == booked.ReferralId && saved.ProfessionalId == 2, "Referral and professional persist");
            Check(f.Resources.GetAssigned(saved).Any(r => r.Type == ResourceType.ExaminationRoom) && f.Resources.GetAssigned(saved).Any(r => r.Name == "ECG machine"), "Room and ECG reserved");
        });
        Run("Specialty matching ignores case and surrounding whitespace", f =>
        {
            var booked = f.Book(3, f.Referral(" cArDiOlOgY "));
            Check(booked.ProfessionalId == 3, "Equivalent specialty accepted");
        });
        Run("Booking without a referral still works", f => Check(f.Book(1, null).ReferralId is null, "Optional referral preserved"));
        Run("Another patient's referral remains rejected", f =>
        {
            int referral = f.Referral();
            Reject<ArgumentException>(() => f.Appointments.BookAppointment(f.Patients.FindById(2)!, 2, Day.AddHours(9), referral));
            Check(f.Mapper.FindAll().Count == 0, "No booking saved");
        });
        Run("Unknown referral remains rejected", f => Reject<ArgumentException>(() => f.Book(2, 999)));
        Run("Mismatched rescheduling preserves original booking and resources", f =>
        {
            var original = f.Book(2, f.Referral());
            var resources = f.Resources.GetAssigned(original).Select(r => r.ResourceId).ToArray();
            Reject<InvalidOperationException>(() => f.Appointments.RescheduleAppointment(original.Id, 1, Day.AddHours(10)));
            Check(original.Status == AppointmentStatus.Booked && f.Mapper.FindById(original.Id)!.Status == AppointmentStatus.Booked, "Original still booked in memory and SQLite");
            Check(f.Mapper.FindAll().Count == 1 && f.Resources.GetAssigned(original).Select(r => r.ResourceId).SequenceEqual(resources), "No replacement or changed allocation");
        });
        Run("Rescheduling to another matching professional still works", f =>
        {
            var original = f.Book(2, f.Referral());
            var replacement = f.Appointments.RescheduleAppointment(original.Id, 3, Day.AddHours(10));
            Check(f.Mapper.FindById(original.Id)!.Status == AppointmentStatus.Cancelled && replacement.Status == AppointmentStatus.Booked && replacement.ReferralId == original.ReferralId, "Replacement preserves referral");
        });
        Run("Completed referral rejects a first booking without reserving anything", f =>
        {
            int referral = f.Referral();
            f.Referrals.UpdateStatus(1, referral, "Completed");
            var error = Reject<InvalidOperationException>(() => f.Book(2, referral));
            Check(error.Message.Contains("completed", StringComparison.OrdinalIgnoreCase), "Explain that the referral is completed");
            Check(f.Mapper.FindAll().Count == 0 && f.Appointments.GetAppointmentsForPatient(1).Length == 0, "No booking saved or added in memory");
            Check(f.Availability.SearchAvailability(2, Day).Contains(Day.AddHours(9)), "Slot remains available");
            Check(f.Resources.GetForClinic(1).All(r => f.Resources.IsFree(r, Day.AddHours(9), Day.AddHours(10))), "No room or equipment reservation leaked");
        });
        Run("Completed referral cannot be reused and existing appointments remain intact", f =>
        {
            int referral = f.Referral();
            var original = f.Book(2, referral);
            var assigned = f.Resources.GetAssigned(original).Select(r => r.ResourceId).ToArray();
            f.Referrals.UpdateStatus(1, referral, "completed");
            Reject<InvalidOperationException>(() => f.Appointments.BookAppointment(f.Patients.FindById(1)!, 3, Day.AddHours(10), referral));
            Check(f.Referrals.FindById(referral)!.Status == "Completed", "Completed status persists in SQLite");
            Check(original.Status == AppointmentStatus.Booked && f.Mapper.FindById(original.Id)!.Status == AppointmentStatus.Booked, "Existing booking remains booked in memory and SQLite");
            Check(f.Mapper.FindAll().Count == 1 && f.Appointments.GetAppointmentsForPatient(1).Length == 1, "No additional appointment created");
            Check(f.Resources.GetAssigned(original).Select(r => r.ResourceId).SequenceEqual(assigned), "Existing resource assignments remain intact");
            Check(f.Availability.SearchAvailability(3, Day).Contains(Day.AddHours(10)), "Requested slot remains available");
            Check(f.Resources.GetForClinic(1).All(r => f.Resources.IsFree(r, Day.AddHours(10), Day.AddHours(11))), "No additional resource reservation leaked");
        });
        Run("Completed referral blocks rescheduling and preserves original reservations", f =>
        {
            int referral = f.Referral();
            var original = f.Book(2, referral);
            var assigned = f.Resources.GetAssigned(original).Select(r => r.ResourceId).ToArray();
            f.Referrals.UpdateStatus(1, referral, "Completed");
            Reject<InvalidOperationException>(() => f.Appointments.RescheduleAppointment(original.Id, 3, Day.AddHours(10)));
            Check(original.Status == AppointmentStatus.Booked && f.Mapper.FindById(original.Id)!.Status == AppointmentStatus.Booked, "Original remains booked in memory and SQLite");
            Check(f.Mapper.FindAll().Count == 1 && f.Appointments.GetAppointmentsForPatient(1).Length == 1, "No replacement created");
            Check(f.Resources.GetAssigned(original).Select(r => r.ResourceId).SequenceEqual(assigned), "Original resource assignments remain intact");
            Check(f.Resources.GetAssigned(original).All(r => !f.Resources.IsFree(r, original.Start, original.End)), "Original resources stay reserved");
            Check(f.Availability.SearchAvailability(3, Day).Contains(Day.AddHours(10)), "Replacement slot remains available");
        });
        foreach (string status in new[] { "Pending", "Accepted" })
            Run($"{status} referral can still link multiple matching appointments", f =>
            {
                int referral = f.Referral();
                f.Referrals.UpdateStatus(1, referral, status);
                var first = f.Book(2, referral);
                var second = f.Appointments.BookAppointment(f.Patients.FindById(1)!, 3, Day.AddHours(10), referral);
                Check(first.ReferralId == referral && second.ReferralId == referral && f.Mapper.FindAll().Count == 2, "Both appointments persist with the active referral");
            });
        Run("External referral derives and persists the requested professional's specialty", f =>
        {
            var referral = f.Referrals.CreateExternal(1, "External QA physician", null, "Fictional reason", "Normal", requestedProfessionalId: 2);
            var reloadedService = new ReferralService(f.Patients, f.Availability, new ReferralMapper(new ReferralGateway(f.Database)));
            var saved = reloadedService.FindById(referral.Id)!;
            Check(saved.RequestedProfessionalId == 2 && saved.RequestedSpecialty == "Cardiology", "Doctor and inferred specialty persist");
            Check(reloadedService.GetForPatient(1).Single().RequestedProfessionalId == 2, "Patient's referral list preserves target");
            Check(saved.ReferringProfessionalId is null && saved.ReferringProfessionalName == "External QA physician", "External sender remains separate from recipient");
        });
        Run("Internal referral keeps referring and requested professionals separate", f =>
        {
            var referral = f.Referrals.CreateByDoctor(1, 1, null, "Fictional reason", "Normal", requestedProfessionalId: 2);
            var saved = f.Referrals.FindById(referral.Id)!;
            Check(saved.ReferringProfessionalId == 1 && saved.RequestedProfessionalId == 2 && saved.RequestedSpecialty == "Cardiology", "Source and target are stored separately");
        });
        Run("Unknown professional and missing referral destination are rejected", f =>
        {
            Reject<ArgumentException>(() => f.Referrals.CreateExternal(1, "External QA physician", null, "Fictional reason", "Normal", requestedProfessionalId: 999));
            Reject<ArgumentException>(() => f.Referrals.CreateExternal(1, "External QA physician", " ", "Fictional reason", "Normal"));
            Check(f.Referrals.GetForPatient(1).Length == 0, "Invalid referrals are not saved");
        });
        Run("Selected professional determines specialty even when a caller supplies another", f =>
        {
            var referral = f.Referrals.CreateExternal(1, "External QA physician", "Family Medicine", "Fictional reason", "Normal", requestedProfessionalId: 2);
            Check(f.Referrals.FindById(referral.Id)!.RequestedSpecialty == "Cardiology", "Specialty is derived from target");
        });
        Run("Professional referral rejects a different doctor of the same specialty", f =>
        {
            int referral = f.TargetedReferral();
            var error = Reject<InvalidOperationException>(() => f.Book(3, referral));
            Check(error.Message.Contains("professional ID 2"), "Explain the requested professional");
            Check(f.Mapper.FindAll().Count == 0 && f.Appointments.GetAppointmentsForPatient(1).Length == 0, "No booking saved or added in memory");
            Check(f.Resources.GetForClinic(1).All(r => f.Resources.IsFree(r, Day.AddHours(9), Day.AddHours(10))), "No reservation leaked");
            Check(f.Book(2, referral).ProfessionalId == 2, "Requested doctor can use that same slot");
        });
        Run("Professional referral blocks rescheduling to a different matching specialist", f =>
        {
            var original = f.Book(2, f.TargetedReferral());
            var assigned = f.Resources.GetAssigned(original).Select(r => r.ResourceId).ToArray();
            Reject<InvalidOperationException>(() => f.Appointments.RescheduleAppointment(original.Id, 3, Day.AddHours(10)));
            Check(original.Status == AppointmentStatus.Booked && f.Mapper.FindById(original.Id)!.Status == AppointmentStatus.Booked && f.Mapper.FindAll().Count == 1, "Original booking remains intact");
            Check(f.Resources.GetAssigned(original).Select(r => r.ResourceId).SequenceEqual(assigned), "Original assignments remain intact");
            Check(f.Resources.GetAssigned(original).All(r => !f.Resources.IsFree(r, original.Start, original.End)), "Original resources stay reserved");
        });
        Run("Professional referral allows rescheduling with the requested doctor", f =>
        {
            var original = f.Book(2, f.TargetedReferral());
            var replacement = f.Appointments.RescheduleAppointment(original.Id, 2, Day.AddHours(10));
            Check(f.Mapper.FindById(original.Id)!.Status == AppointmentStatus.Cancelled && replacement.Status == AppointmentStatus.Booked && replacement.ProfessionalId == 2 && replacement.ReferralId == original.ReferralId, "Reschedule keeps the target and referral");
        });
        Run("Professional referral can link multiple appointments with the target doctor", f =>
        {
            int referral = f.TargetedReferral();
            f.Book(2, referral);
            f.Appointments.BookAppointment(f.Patients.FindById(1)!, 2, Day.AddHours(10), referral);
            Check(f.Mapper.FindAll().Count == 2 && f.Mapper.FindAll().All(a => a.ProfessionalId == 2 && a.ReferralId == referral), "Both appointments persist with the target doctor");
        });
        Run("Completed professional referral remains rejected", f =>
        {
            int referral = f.TargetedReferral();
            f.Referrals.UpdateStatus(1, referral, "Completed");
            Reject<InvalidOperationException>(() => f.Book(2, referral));
            Check(f.Mapper.FindAll().Count == 0, "No booking saved");
        });
        foreach (bool hasAutomatic in new[] { true, false })
            Run($"Legacy database migration preserves data (IsAutomatic present: {hasAutomatic})", f =>
            {
                int referral = f.Referral();
                var original = f.Book(2, referral);
                var assigned = f.Resources.GetAssigned(original).Select(r => r.ResourceId).ToArray();
                using (var db = f.Database.CreateConnection())
                using (var command = db.CreateCommand())
                {
                    command.CommandText = "ALTER TABLE Referrals DROP COLUMN RequestedProfessionalId;";
                    command.ExecuteNonQuery();
                    if (!hasAutomatic)
                    {
                        command.CommandText = "ALTER TABLE AppointmentResource DROP COLUMN IsAutomatic;";
                        command.ExecuteNonQuery();
                    }
                }
                new DatabaseInitializer(f.Database).Initialize();
                new DatabaseInitializer(f.Database).Initialize();
                var saved = f.Referrals.FindById(referral)!;
                Check(saved.RequestedProfessionalId is null && saved.RequestedSpecialty == "Cardiology" && saved.ClinicalReason == "Fictional test reason", "Existing specialty referral is preserved");
                Check(f.Mapper.FindById(original.Id)!.Status == AppointmentStatus.Booked && f.Resources.GetAssigned(original).Select(r => r.ResourceId).SequenceEqual(assigned), "Existing booking and allocations survive migration");
                Check(f.Referrals.FindById(f.TargetedReferral())!.RequestedProfessionalId == 2, "Migrated database saves new target referrals");
                using var connection = f.Database.CreateConnection();
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "UPDATE Referrals SET RequestedProfessionalId=999 WHERE Id=" + referral;
                Reject<SqliteException>(() => cmd.ExecuteNonQuery());
            });
        RunCalendarExportChecks();
        RunPatientOverlapChecks();
        RunRescheduleSaveFailureChecks();
        RunWaitlistAtomicityChecks();
        Console.WriteLine($"Regression checks: {checks - failures} passed, {failures} failed.");
        Environment.ExitCode = failures == 0 ? 0 : 1;
    }
    private static void Run(string name, Action<Fixture> check)
    {
        checks++;
        try { using var f = new Fixture(); check(f); Console.WriteLine("PASS: " + name); }
        catch (Exception e) { failures++; Console.WriteLine($"FAIL: {name}: {e}"); }
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static T Reject<T>(Action action) where T : Exception
    { try { action(); } catch (T e) { return e; } throw new Exception("Expected " + typeof(T).Name); }

    private sealed class Fixture : IDisposable
    {
        private readonly string directory = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "ats-referral-specialty-" + Guid.NewGuid().ToString("N")));
        public AvailabilityService Availability { get; }
        public PatientService Patients { get; }
        public AppointmentMapper Mapper { get; }
        public ResourceService Resources { get; }
        public AppointmentService Appointments { get; }
        public ReferralService Referrals { get; }
        public DatabaseConnection Database { get; }
        public Fixture()
        {
            var database = Database = new DatabaseConnection(Path.Combine(directory, "test.db"));
            new DatabaseInitializer(database).Initialize();
            using (var db = database.CreateConnection())
            using (var cmd = db.CreateCommand())
            {
                cmd.CommandText = @"
                    INSERT INTO Patients(Id,FirstName,LastName,DateOfBirth,PhoneNumber) VALUES(1,'QA','Alice','2000-01-01','555-0101'),(2,'QA','Bob','2000-01-02','555-0102');
                    INSERT INTO MedicalProfessionals VALUES(1,'QA','Family','Dr','Family Medicine'),(2,'QA','Cardio','Dr','Cardiology'),(3,'QA','CardioTwo','Dr',' CARDIOLOGY ');
                    INSERT INTO ClinicLocations(Id,Name) VALUES(1,'QA clinic');
                    INSERT INTO Resources(Name,Type,ClinicLocationId) VALUES('QA room','ExaminationRoom',1),('ECG machine','Equipment',1);";
                cmd.ExecuteNonQuery();
            }
            var patientMapper = new PatientMapper(new PatientGateway(database));
            var clinics = new ClinicLocationService(new ClinicLocationMapper(new ClinicLocationGateway(database)));
            Availability = new AvailabilityService(() => Day.AddDays(-1), new MedicalProfessionalMapper(new MedicalProfessionalGateway(database)), new AvailabilityMapper(new AvailabilityGateway(database)), clinics);
            Patients = new PatientService(Availability, patientMapper);
            Referrals = new ReferralService(Patients, Availability, new ReferralMapper(new ReferralGateway(database)));
            Mapper = new AppointmentMapper(new AppointmentGateway(database), patientMapper);
            Resources = new ResourceService(new ResourceGateway(database), Availability);
            Appointments = new AppointmentService(Availability, Mapper, Referrals, Resources);
            foreach (int professional in new[] { 1, 2, 3 })
                foreach (int hour in new[] { 9, 10 }) Availability.CreateAvailability(professional, Day.AddHours(hour), Day.AddHours(hour + 1), 1);
        }
        public int Referral(string specialty = "Cardiology") => Referrals.CreateExternal(1, "External QA physician", specialty, "Fictional test reason", "Normal").Id;
        public int TargetedReferral() => Referrals.CreateExternal(1, "External QA physician", null, "Fictional test reason", "Normal", requestedProfessionalId: 2).Id;
        public Appointment Book(int professional, int? referral) => Appointments.BookAppointment(Patients.FindById(1)!, professional, Day.AddHours(9), referral);
        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            string tempRoot = Path.GetFullPath(Path.GetTempPath());
            if (!directory.StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Unexpected test cleanup path.");
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }
}
