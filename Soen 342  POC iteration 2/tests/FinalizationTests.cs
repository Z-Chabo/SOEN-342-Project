internal static class FinalizationTests
{
    public static void Run()
    {
        string directory = Path.Combine(Path.GetTempPath(), "ats-finalization-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            string schemaPath = Path.Combine(AppContext.BaseDirectory, "Persistence", "schema.sql");
            string legacyPath = Path.Combine(directory, "legacy.sql");
            File.WriteAllText(legacyPath, File.ReadAllText(schemaPath)
                .Replace("Status IN (0, 1, 2)", "Status IN (0, 1)")
                .Replace("    AdditionalNotes TEXT NULL,\n", ""));
            var database = new DatabaseConnection(Path.Combine(directory, "test.db"));
            new DatabaseInitializer(database, legacyPath).Initialize();
            using (var connection = database.CreateConnection())
            {
                using var command = connection.CreateCommand();
                command.CommandText = @"
                    INSERT INTO Patients VALUES (1, 'Test patient');
                    INSERT INTO MedicalProfessionals VALUES (1, 'Test', 'Doctor', 'Dr', 'General');
                    INSERT INTO Appointments (Id,PatientId,ProfessionalId,Start,End,Status,Method)
                    VALUES (1,1,1,'2030-01-01T09:00:00','2030-01-01T10:00:00',0,0),
                           (2,1,1,'2030-01-02T09:00:00','2030-01-02T10:00:00',1,0),
                           (3,1,1,'2030-01-03T09:00:00','2030-01-03T10:00:00',0,0);";
                command.ExecuteNonQuery();
            }
            var initializer = new DatabaseInitializer(database, schemaPath);
            initializer.Initialize();
            initializer.Initialize(); // Startup upgrades must be repeatable.
            var mapper = new AppointmentMapper(new AppointmentGateway(database),
                new PatientMapper(new PatientGateway(database)));
            var availability = new AvailabilityService();
            var service = new AppointmentService(availability, mapper);
            Check(service.GetAppointmentsForProfessional(1).Length == 3,
                "List all appointments for the selected professional");
            Check(service.GetAppointmentsForProfessional(2).Length == 0,
                "Do not list another professional's appointments");
            service.FinalizeAppointment(1, "  Confidential follow-up notes  ");
            var saved = mapper.FindById(1)!;
            Check(saved.Status == AppointmentStatus.Completed && saved.AdditionalNotes == "Confidential follow-up notes",
                "Completed status and notes survive reloading");
            Reject<InvalidOperationException>(() => service.FinalizeAppointment(1));
            Reject<InvalidOperationException>(() => service.FinalizeAppointment(2));
            Reject<InvalidOperationException>(() => service.CancelAppointment(1));
            Reject<ArgumentOutOfRangeException>(() => service.FinalizeAppointment(0));
            Reject<ArgumentException>(() => service.FinalizeAppointment(999));
            using (var connection = database.CreateConnection())
            {
                using var command = connection.CreateCommand();
                command.CommandText = "CREATE TRIGGER FailSave BEFORE UPDATE ON Appointments BEGIN SELECT RAISE(ABORT, 'test failure'); END;";
                command.ExecuteNonQuery();
            }
            Reject<Microsoft.Data.Sqlite.SqliteException>(() => service.FinalizeAppointment(3, "must roll back"));
            using (var connection = database.CreateConnection())
            {
                using var command = connection.CreateCommand();
                command.CommandText = "DROP TRIGGER FailSave;";
                command.ExecuteNonQuery();
            }
            service.FinalizeAppointment(3, "  "); // Also proves the failed call restored Booked in memory.
            Check(mapper.FindById(3)!.AdditionalNotes is null, "Blank notes remain optional");
            Check(mapper.FindAll().Count == 3, "Migration preserves existing appointments");
            var export = new AppointmentExportService(availability, new IcalNetExportGateway(),
                () => new DateTime(2029, 1, 1)).Export(new AppointmentExportFilter.Patient(1));
            Check(export.AppointmentCount == 0 && !export.Content.Contains("Confidential"),
                "Completed/cancelled appointments and confidential notes are excluded from export");
            Console.WriteLine("Finalization and database migration checks passed.");
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(directory, true);
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Reject<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new Exception("Expected " + typeof(T).Name);
    }
}
