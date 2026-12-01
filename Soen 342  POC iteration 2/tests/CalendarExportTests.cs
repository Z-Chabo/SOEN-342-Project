using Ical.Net;

internal static class CalendarExportTests
{
    public static void Run()
    {
        var today = new DateTime(2026, 11, 17);
        var availability = new AvailabilityService(() => today.AddDays(-10));
        var patients = new PatientService(availability);
        var booking = new AppointmentService(availability);
        var patient = patients.RegisterPatient("Confidential Patient A");
        var otherPatient = patients.RegisterPatient("Confidential Patient B");
        var zone = TimeZoneInfo.FindSystemTimeZoneById("America/Toronto");
        var service = new AppointmentExportService(availability, new IcalNetExportGateway(),
            () => today.AddHours(16), zone);

        Appointment Book(Patient person, int professional, DateTime start, string? type = null)
        {
            availability.CreateAvailability(professional, start, start.AddMinutes(45));
            return booking.BookAppointment(person, professional, start, BookingMethod.InClinic, type);
        }

        var past = Book(patient, 101, today.AddDays(-1).AddHours(9), "Cardiology");
        var sameDay = Book(patient, 101, today.AddHours(9), " Cardiology ");
        var future = Book(patient, 102, today.AddDays(1).AddHours(10), "Cardiology");
        var other = Book(otherPatient, 101, today.AddDays(2).AddHours(11), "Dermatology");
        var cancelled = Book(patient, 101, today.AddDays(3).AddHours(12), "Cardiology");
        booking.CancelAppointment(cancelled.Id);
        booking.CancelAppointment(cancelled.Id); // cancellation is idempotent

        var byProfessional = service.Export(new AppointmentExportFilter.Professional(101));
        ExpectUids(byProfessional, sameDay, other);
        var byPatient = service.Export(new AppointmentExportFilter.Patient(patient.Id));
        ExpectUids(byPatient, sameDay, future);
        ExpectUids(service.Export(new AppointmentExportFilter.Referral(" cardiOLOGY ")), sameDay, future);
        ExpectUids(service.Export(new AppointmentExportFilter.Patient(patient.Id), today.AddDays(-1)), past, sameDay, future);
        ExpectUids(service.Export(new AppointmentExportFilter.Patient(patient.Id), today.AddDays(1)), future);
        ExpectUids(service.Export(new AppointmentExportFilter.Professional(999)));

        var loaded = Calendar.Load(byPatient.Content) ?? throw new Exception("Calendar failed to parse.");
        var exported = loaded.Events.Single(e => e.Uid == sameDay.CalendarUid);
        Check(sameDay.End == sameDay.DateTime.AddMinutes(45), "Preserve the selected availability's end");
        Check(exported.DtStart!.Value == today.AddHours(14)
            && exported.DtEnd!.Value == today.AddHours(14).AddMinutes(45), "Toronto winter times export as UTC");
        Check(byPatient.Content.Contains("DTSTART:20261117T140000Z"), "UTC marker in calendar file");
        Check(loaded.Events.All(e => e.DtStamp != null && e.Summary == "Medical appointment"), "Required metadata and generic title");
        foreach (var result in new[] { byPatient, byProfessional, service.Export(new AppointmentExportFilter.Referral("Cardiology")) })
        {
            Check(!result.Content.Contains(patient.Name) && !result.Content.Contains(otherPatient.Name)
                && !result.Content.Contains("Cardiology") && !result.Content.Contains("Dermatology"),
                "Calendar excludes patient identities and referral information for every export type");
            Check(!result.Content.Contains("DESCRIPTION:") && !result.Content.Contains("ATTENDEE")
                && !result.Content.Contains("X-PATIENT"), "No confidential detail fields serialized");
            Check(result.Content.StartsWith("BEGIN:VCALENDAR\r\n")
                && result.Content.Contains("VERSION:2.0\r\n") && result.Content.Contains("PRODID:"), "Basic iCalendar structure");
            Check(!result.Content.Replace("\r\n", "").Contains('\n'), "iCalendar uses CRLF line endings");
        }
        ExpectUids(service.Export(new AppointmentExportFilter.Patient(patient.Id)), sameDay, future);
        Check(availability.SearchAvailability(101, cancelled.DateTime.Date).Contains(cancelled.DateTime),
            "Cancelled booking releases its slot");
        var replacement = booking.BookAppointment(otherPatient, 101, cancelled.DateTime, BookingMethod.ByPhone);
        Check(replacement.CalendarUid != cancelled.CalendarUid, "Replacement booking gets a new UID");
        Reject<ArgumentException>(() => service.Export(new AppointmentExportFilter.Patient(0)));
        Reject<ArgumentException>(() => service.Export(new AppointmentExportFilter.Referral(" ")));
        Reject<ArgumentNullException>(() => service.Export(null!));
        Reject<ArgumentException>(() => booking.CancelAppointment(999));

        // The service also works with a test gateway: domain behavior does not
        // depend on Ical.Net, and only sanitized events cross the boundary.
        var recording = new RecordingGateway();
        var independent = new AppointmentExportService(availability, recording, () => today, zone);
        var captured = independent.Export(new AppointmentExportFilter.Patient(patient.Id));
        Check(captured.Content == "serialized by test gateway" && recording.Events.Count == 2,
            "Gateway can be replaced without changing domain selection");

        var summer = Book(patient, 101, new DateTime(2027, 7, 1, 9, 0, 0));
        var summerResult = service.Export(new AppointmentExportFilter.Patient(patient.Id), summer.DateTime.Date);
        Check(summerResult.Content.Contains("DTSTART:20270701T130000Z"), "Toronto daylight-saving offset");
        var invalid = Book(patient, 101, new DateTime(2027, 3, 14, 2, 0, 0));
        Reject<ArgumentException>(() => service.Export(new AppointmentExportFilter.Professional(101), invalid.DateTime.Date));
        Console.WriteLine("All calendar export checks passed.");
    }

    private sealed class RecordingGateway : ICalendarExportGateway
    {
        public IReadOnlyCollection<CalendarExportEvent> Events { get; private set; } = Array.Empty<CalendarExportEvent>();
        public string Serialize(IReadOnlyCollection<CalendarExportEvent> events)
        {
            Events = events;
            return "serialized by test gateway";
        }
    }

    private static void ExpectUids(CalendarExportResult result, params Appointment[] appointments)
    {
        var loaded = Calendar.Load(result.Content) ?? throw new Exception("Calendar failed to parse.");
        Check(result.AppointmentCount == appointments.Length
            && loaded.Events.Select(e => e.Uid).Order().SequenceEqual(appointments.Select(a => a.CalendarUid).Order()),
            "Matching appointments and stable calendar UIDs");
    }

    private static void Check(bool condition, string description)
    {
        if (!condition) throw new Exception(description);
    }

    private static void Reject<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}.");
    }
}
