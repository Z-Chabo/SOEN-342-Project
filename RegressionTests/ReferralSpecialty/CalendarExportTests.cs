using Microsoft.Data.Sqlite;

internal static partial class ReferralSpecialtyTests
{
    private static void RunCalendarExportChecks()
    {
        Run("Calendar export includes event UIDs without storing them in SQLite", f =>
        {
            f.Book(1, null);
            string content = Export(f.Availability);
            Check(content.Contains("BEGIN:VCALENDAR") && content.Contains("SUMMARY:Medical appointment"), "Calendar has its basic structure and generic event title");
            Check(CalendarSnapshot(content).Length == 1, "Export includes one event with UID, start and end");
            using var connection = f.Database.CreateConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA table_info(Appointments);";
            using var reader = command.ExecuteReader();
            while (reader.Read())
                Check(reader.GetString(1) != "CalendarUid", "Calendar UID is not part of the database schema");
        });
        Run("Reloading appointments preserves exported times and private-data exclusion", f =>
        {
            f.Book(1, null);
            BookAt(f, 10);
            f.Availability.CreateAvailability(1, Day.AddHours(11), Day.AddHours(12), 1);
            BookAt(f, 11);
            string before = Export(f.Availability);
            var reloaded = ReloadCalendarServices(f);
            string after = Export(reloaded.Availability);
            Check(CalendarSnapshot(before).Length == 3 && CalendarSnapshot(after).Length == 3, "Three appointments export before and after reload");
            Check(CalendarTimes(before).SequenceEqual(CalendarTimes(after)), "Appointment times remain the same");
            Check(reloaded.Mapper.FindAll().Count == 3 && reloaded.Mapper.FindByPatient(1).Count == 3 && reloaded.Mapper.FindByProfessional(1).Count == 3, "Appointment lookup paths still work");
            Check(!after.Contains("QA Alice") && !after.Contains("555-0101"), "Calendar excludes tested patient identity data");
        });
        Run("Completed and cancelled appointments stay excluded from calendar export", f =>
        {
            var completed = f.Book(1, null);
            f.Appointments.RegisterArrival(completed.Id, Day.AddHours(8));
            f.Appointments.FinalizeAppointment(completed.Id, "Fictional consultation note");
            var cancelled = BookAt(f, 10);
            f.Appointments.CancelAppointment(cancelled.Id);
            var reloaded = ReloadCalendarServices(f);
            Check(reloaded.Mapper.FindById(completed.Id)!.Arrived && reloaded.Mapper.FindById(completed.Id)!.AdditionalNotes == "Fictional consultation note", "Arrival and notes still persist");
            Check(CalendarSnapshot(Export(reloaded.Availability)).Length == 0, "Only booked appointments are exported");
        });
        Run("Rescheduling exports only the replacement appointment", f =>
        {
            var original = f.Book(1, null);
            var replacement = f.Appointments.RescheduleAppointment(original.Id, 1, Day.AddHours(10));
            var reloaded = ReloadCalendarServices(f);
            Check(reloaded.Mapper.FindById(original.Id)!.Status == AppointmentStatus.Cancelled && reloaded.Mapper.FindById(replacement.Id)!.Status == AppointmentStatus.Booked, "Original and replacement statuses persist");
            string content = Export(reloaded.Availability);
            Check(CalendarSnapshot(content).Length == 1 && content.Contains("DTSTART:" + Day.ToString("yyyyMMdd") + "T100000Z"), "Only the new appointment time is exported");
        });
    }

    private static Appointment BookAt(Fixture f, int hour) =>
        f.Appointments.BookAppointment(f.Patients.FindById(1)!, 1, Day.AddHours(hour));

    private static string Export(AvailabilityService availability) =>
        new AppointmentExportService(availability, new IcalNetExportGateway(), () => Day.AddDays(-1), TimeZoneInfo.Utc)
            .Export(new AppointmentExportFilter.Patient(1)).Content;

    private static string[] CalendarSnapshot(string content)
    {
        var events = new List<string>();
        var fields = new List<string>();
        foreach (string line in content.Replace("\r\n", "\n").Split('\n'))
        {
            if (line == "BEGIN:VEVENT") fields.Clear();
            else if (line.StartsWith("UID:") || line.StartsWith("DTSTART:") || line.StartsWith("DTEND:")) fields.Add(line);
            else if (line == "END:VEVENT")
            {
                Check(fields.Count == 3 && fields.All(value => value.Split(':', 2)[1].Length > 0), "Event contains UID, start and end");
                events.Add(string.Join("|", fields.OrderBy(value => value)));
            }
        }
        return events.OrderBy(value => value).ToArray();
    }

    private static string[] CalendarTimes(string content) => content.Replace("\r\n", "\n").Split('\n')
        .Where(line => line.StartsWith("DTSTART:") || line.StartsWith("DTEND:")).OrderBy(line => line).ToArray();

    private static (AvailabilityService Availability, AppointmentMapper Mapper, AppointmentService Appointments)
        ReloadCalendarServices(Fixture f, bool withResources = false)
    {
        var patients = new PatientMapper(new PatientGateway(f.Database));
        var clinics = new ClinicLocationService(new ClinicLocationMapper(new ClinicLocationGateway(f.Database)));
        var availability = new AvailabilityService(() => Day.AddDays(-1),
            new MedicalProfessionalMapper(new MedicalProfessionalGateway(f.Database)),
            new AvailabilityMapper(new AvailabilityGateway(f.Database)), clinics);
        _ = new PatientService(availability, patients);
        var mapper = new AppointmentMapper(new AppointmentGateway(f.Database), patients);
        var appointments = new AppointmentService(availability, mapper,
            resources: withResources ? new ResourceService(new ResourceGateway(f.Database), availability) : null);
        return (availability, mapper, appointments);
    }

    private static void CheckDatabaseIntegrity(Fixture f)
    {
        using var connection = f.Database.CreateConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check;";
        Check((string?)command.ExecuteScalar() == "ok", "SQLite integrity remains valid");
        command.CommandText = "PRAGMA foreign_key_check;";
        using var reader = command.ExecuteReader();
        Check(!reader.Read(), "No broken foreign keys");
    }
}
