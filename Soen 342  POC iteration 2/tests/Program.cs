using System.Collections.Concurrent;

internal static class Tests
{
    private static readonly DateTime Today = new(2026, 11, 17);

    private static void Main()
    {
        FinalizationTests.Run();
        CheckPatientRegistry();
        CalendarExportTests.Run();
        CheckRepeatingAvailability();
        var availability = new AvailabilityService(() => Today.AddHours(10));
        var service = new AppointmentService(availability);
        var Patient = new PatientService(availability).RegisterPatient("John");
        var tomorrow = Today.AddDays(1);
        Check(availability.SearchAvailability(101, tomorrow).Count == 0, "Start with no availability");
        Reject<InvalidOperationException>(() => service.BookAppointment(Patient, 101, tomorrow.AddHours(10), BookingMethod.InClinic));
        foreach (var date in new[] { Today.AddDays(-1), Today, tomorrow })
            foreach (var professionalId in new[] { 101, 102 })
                for (int hour = 9; hour < 17; hour++)
                    availability.CreateAvailability(professionalId, date.AddHours(hour), date.AddHours(hour + 1));

        Reject<ArgumentOutOfRangeException>(() => availability.CreateAvailability(0, tomorrow, tomorrow.AddHours(1)));
        Reject<ArgumentException>(() => availability.CreateAvailability(101, tomorrow, tomorrow));
        Reject<ArgumentException>(() => availability.CreateAvailability(101, tomorrow.AddHours(1), tomorrow));
        Reject<InvalidOperationException>(() => availability.CreateAvailability(101, tomorrow.AddHours(9), tomorrow.AddHours(10)));
        Reject<InvalidOperationException>(() => availability.CreateAvailability(101, tomorrow.AddHours(8.5), tomorrow.AddHours(9.5)));
        Reject<InvalidOperationException>(() => availability.CreateAvailability(101, tomorrow.AddHours(8), tomorrow.AddHours(18)));

        var shortSlot = availability.CreateAvailability(103, tomorrow.AddHours(8), tomorrow.AddHours(8).AddMinutes(45));
        var adjacent = availability.CreateAvailability(103, shortSlot.End, tomorrow.AddHours(9).AddMinutes(15));
        Check(shortSlot.Id != adjacent.Id && shortSlot.ProfessionalId == 103, "Unique availability IDs and professional");
        Check(availability.SearchAvailability(103, tomorrow).SequenceEqual(new[] { shortSlot.Start, adjacent.Start }), "Variable durations and adjacent slots");
        service.BookAppointment(Patient, 103, adjacent.Start, BookingMethod.ByPhone);
        Check(availability.SearchAvailability(103, tomorrow).SequenceEqual(new[] { shortSlot.Start }), "Book a non-hourly slot");
        Check(availability.SearchAvailability(101, tomorrow).Count == 8, "Eight hourly slots");
        Check(availability.SearchAvailability(101, Today).First() == Today.AddHours(11), "Exclude elapsed slots");
        Check(availability.SearchAvailability(101, Today.AddDays(-1)).Count == 0, "Exclude past dates");

        var walkIn = service.BookAppointment(Patient, 101, tomorrow.AddHours(10), BookingMethod.InClinic);
        var phone = service.BookAppointment(Patient, 101, tomorrow.AddHours(11), BookingMethod.ByPhone);
        Check(walkIn.Method == BookingMethod.InClinic && phone.Method == BookingMethod.ByPhone,
            "Preserve booking method");
        Check(walkIn.Patient == Patient && walkIn.ProfessionalId == 101 && walkIn.Id != phone.Id,
            "Preserve booking details and unique IDs");
        Check(availability.SearchAvailability(101, tomorrow).Count == 6, "Remove booked slots");
        Check(availability.SearchAvailability(102, tomorrow).Count == 8, "Separate professional schedules");
        Reject<InvalidOperationException>(() => service.BookAppointment(Patient, 101, walkIn.DateTime, BookingMethod.ByPhone));
        foreach (var time in new[] { Today.AddHours(9), tomorrow.AddHours(8), tomorrow.AddHours(17), tomorrow.AddHours(12).AddMinutes(30) })
            Reject<InvalidOperationException>(() => service.BookAppointment(Patient, 101, time, BookingMethod.InClinic));
        Reject<ArgumentNullException>(() => service.BookAppointment(null!, 101, tomorrow.AddHours(12), BookingMethod.ByPhone));
        Reject<ArgumentException>(() => service.BookAppointment(new Patient(), 101, tomorrow.AddHours(12), BookingMethod.ByPhone));
        Reject<ArgumentOutOfRangeException>(() => availability.SearchAvailability(0, tomorrow));
        Reject<ArgumentOutOfRangeException>(() => service.BookAppointment(Patient, 0, tomorrow.AddHours(12), BookingMethod.ByPhone));
        Reject<ArgumentOutOfRangeException>(() => service.BookAppointment(Patient, 101, tomorrow.AddHours(12), (BookingMethod)99));

        var attempts = new ConcurrentBag<Appointment>();
        Parallel.For(0, 20, _ =>
        {
            try { attempts.Add(service.BookAppointment(Patient, 101, tomorrow.AddHours(12), BookingMethod.ByPhone)); }
            catch (InvalidOperationException) { }
        });
        Check(attempts.Count == 1, "Only one concurrent booking succeeds");
        Console.WriteLine("All appointment workflow checks passed.");
    }

    private static void CheckPatientRegistry()
    {
        var availability = new AvailabilityService(() => Today);
        var registry = new PatientService(availability);
        var booking = new AppointmentService(availability);
        Check(registry.SearchByName("").Count == 0, "Registry starts empty");
        Reject<ArgumentException>(() => registry.RegisterPatient("  "));
        Reject<ArgumentException>(() => registry.RegisterPatient(null!));
        Reject<ArgumentOutOfRangeException>(() => registry.FindById(0));
        var john = registry.RegisterPatient(" John ");
        var sameName = registry.RegisterPatient("John");
        Check(john.Id != sameName.Id && john.Name == "John", "Assign unique IDs and trim names");
        Check(registry.SearchByName("OH").Count == 2, "Search is case insensitive; names may repeat");
        Check(new PatientService(availability).FindById(john.Id) == john, "Registry is shared across services");
        Check(registry.FindById(999) is null, "Unknown patient is not found");
        var snapshot = registry.SearchByName("");
        snapshot.Clear();
        Check(registry.SearchByName("").Count == 2, "Returned list cannot clear the registry");

        var start = Today.AddDays(1).AddHours(9);
        availability.CreateAvailability(101, start, start.AddHours(1));
        availability.CreateAvailability(101, start.AddHours(1), start.AddHours(2));
        Reject<ArgumentException>(() => booking.BookAppointment(
            new Patient { Id = 999, Name = "Unknown" }, 101, start, BookingMethod.InClinic));
        Check(availability.SearchAvailability(101, start.Date).Count == 2,
            "Rejected patient leaves the slot available");
        var first = booking.BookAppointment(john, 101, start, BookingMethod.InClinic);
        var second = booking.BookAppointment(new Patient { Id = john.Id, Name = "Changed" },
            101, start.AddHours(1), BookingMethod.ByPhone);
        Check(ReferenceEquals(first.Patient, john) && ReferenceEquals(second.Patient, john)
            && registry.SearchByName("").Count == 2, "Bookings reuse the canonical patient record");

        var ids = new ConcurrentBag<int>();
        Parallel.For(0, 20, _ => ids.Add(registry.RegisterPatient("Concurrent").Id));
        Check(ids.Distinct().Count() == 20, "Concurrent registrations have unique IDs");
    }

    private static void CheckRepeatingAvailability()
    {
        var availability = new AvailabilityService(() => new DateTime(2026, 10, 31));
        var service = new AppointmentService(availability);
        var Patient = new PatientService(availability).RegisterPatient("John");
        var first = new DateTime(2026, 11, 1);
        var last = new DateTime(2026, 11, 30);
        var monday = new[] { DayOfWeek.Monday };
        var start = TimeSpan.FromHours(9);
        var end = TimeSpan.FromHours(12);
        var duration = TimeSpan.FromMinutes(30);
        var slots = availability.CreateRepeatingAvailability(101, first, last, monday, start, end, duration);
        Check(slots.Count == 30 && slots.All(s => s.Start.DayOfWeek == DayOfWeek.Monday && s.End - s.Start == duration),
            "Five Mondays with six half-hour slots each");
        Check(slots.First().Start == first.AddDays(1).AddHours(9) && slots.Last().End == last.AddHours(12),
            "Inclusive date range and daily boundaries");
        Check(availability.SearchAvailability(101, first.AddDays(2)).Count == 0, "No slots on unselected days");
        service.BookAppointment(Patient, 101, slots[0].Start, BookingMethod.ByPhone);
        Check(availability.SearchAvailability(101, slots[0].Start.Date).Count == 5, "Book generated availability");

        var multiple = availability.CreateRepeatingAvailability(102, first, first.AddDays(6),
            new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Monday }, start, end, TimeSpan.FromMinutes(45));
        Check(multiple.Count == 8, "Multiple weekdays, duplicate weekdays and 45-minute slots");
        Check(availability.CreateRepeatingAvailability(103, first, first, monday, start, end, duration).Count == 0,
            "No matching weekdays returns no slots");
        Reject<ArgumentOutOfRangeException>(() => availability.CreateRepeatingAvailability(0, first, last, monday, start, end, duration));
        Reject<ArgumentException>(() => availability.CreateRepeatingAvailability(103, last, first, monday, start, end, duration));
        Reject<ArgumentNullException>(() => availability.CreateRepeatingAvailability(103, first, last, null!, start, end, duration));
        foreach (var days in new[] { Array.Empty<DayOfWeek>(), new[] { (DayOfWeek)7 } })
            Reject<ArgumentException>(() => availability.CreateRepeatingAvailability(103, first, last, days, start, end, duration));
        foreach (var invalid in new[] { TimeSpan.Zero, TimeSpan.FromMinutes(-30), TimeSpan.FromMinutes(40), TimeSpan.FromHours(4) })
            Reject<ArgumentException>(() => availability.CreateRepeatingAvailability(103, first, last, monday, start, end, invalid));
        Reject<ArgumentException>(() => availability.CreateRepeatingAvailability(103, first, last, monday, end, start, duration));
        Reject<ArgumentException>(() => availability.CreateRepeatingAvailability(103, first, last, monday, TimeSpan.FromHours(-1), end, duration));
        Reject<ArgumentException>(() => availability.CreateRepeatingAvailability(103, first, last, monday, start, TimeSpan.FromHours(25), duration));

        availability.CreateAvailability(103, last.AddHours(10), last.AddHours(11));
        Reject<InvalidOperationException>(() => availability.CreateRepeatingAvailability(103, first, last, monday, start, end, duration));
        Check(availability.SearchAvailability(103, first.AddDays(1)).Count == 0 && availability.SearchAvailability(103, last).Count == 1,
            "Late conflict leaves the entire schedule unchanged");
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
