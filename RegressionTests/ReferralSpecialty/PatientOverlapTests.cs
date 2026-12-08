using Microsoft.Data.Sqlite;

internal static partial class ReferralSpecialtyTests
{
    private static void RunPatientOverlapChecks()
    {
        Run("Patient cannot book another doctor at the same time", f =>
        {
            SpareRoom(f);
            var original = f.Book(2, null);
            var assigned = f.Resources.GetAssigned(original).Select(r => r.ResourceId).ToArray();
            var error = Reject<InvalidOperationException>(() => f.Book(1, null));
            Check(error.Message == "This patient already has an appointment at this time. Choose another time.", "Patient gets a clear overlap message");
            Check(error.InnerException is null, "Conflict is rejected before SQLite");
            Check(f.Mapper.FindAll().Count == 1 && f.Appointments.GetAppointmentsForPatient(1).Length == 1, "No extra appointment is saved or added in memory");
            Check(f.Resources.GetAssigned(original).Select(r => r.ResourceId).SequenceEqual(assigned), "Original resource reservations are unchanged");
        });
        foreach (int offset in new[] { -30, 30 })
            Run($"Patient overlap includes partially overlapping appointments ({offset} minutes)", f =>
            {
                SpareRoom(f);
                var day = Day.AddDays(1);
                f.Availability.CreateAvailability(2, day.AddHours(10), day.AddHours(11), 1);
                f.Availability.CreateAvailability(1, day.AddHours(10).AddMinutes(offset), day.AddHours(11).AddMinutes(offset), 1);
                f.Appointments.BookAppointment(f.Patients.FindById(1)!, 2, day.AddHours(10));
                var error = Reject<InvalidOperationException>(() =>
                    f.Appointments.BookAppointment(f.Patients.FindById(1)!, 1, day.AddHours(10).AddMinutes(offset)));
                Check(error.Message.Contains("patient already has an appointment") && error.InnerException is null, "Partial overlap is rejected before saving");
                Check(f.Mapper.FindAll().Count == 1, "No conflicting booking is saved");
            });
        Run("Back-to-back patient appointments remain allowed", f =>
        {
            f.Book(2, null);
            var next = BookAt(f, 10);
            Check(next.Start == Day.AddHours(10) && f.Mapper.FindAll().Count == 2, "An appointment can start when the previous one ends");
        });
        foreach (bool completed in new[] { false, true })
            Run($"Inactive appointment does not cause a patient overlap (completed: {completed})", f =>
            {
                SpareRoom(f);
                var original = f.Book(2, null);
                if (completed) f.Appointments.FinalizeAppointment(original.Id);
                else f.Appointments.CancelAppointment(original.Id);
                Check(f.Book(1, null).Status == AppointmentStatus.Booked && f.Mapper.FindAll().Count == 2, "Only booked appointments block the patient's time");
            });
        Run("Different patients can see different doctors at the same time", f =>
        {
            SpareRoom(f);
            f.Book(2, null);
            var second = f.Appointments.BookAppointment(f.Patients.FindById(2)!, 1, Day.AddHours(9));
            Check(second.Patient.Id == 2 && f.Mapper.FindAll().Count == 2, "A different patient's booking remains valid");
        });
        Run("Failed overlapping reschedule preserves bookings and resources", f =>
        {
            SpareRoom(f);
            var original = f.Book(2, null);
            BookAt(f, 10);
            var assigned = f.Resources.GetAssigned(original).Select(r => r.ResourceId).ToArray();
            var error = Reject<InvalidOperationException>(() => f.Appointments.RescheduleAppointment(original.Id, 2, Day.AddHours(10)));
            Check(error.Message.Contains("patient already has an appointment"), "Rescheduling shows the patient conflict");
            Check(original.Status == AppointmentStatus.Booked && f.Mapper.FindById(original.Id)!.Status == AppointmentStatus.Booked && f.Mapper.FindAll().Count == 2, "Both existing appointments remain booked");
            Check(f.Resources.GetAssigned(original).Select(r => r.ResourceId).SequenceEqual(assigned), "Original resource assignments remain intact");
        });
        Run("Rescheduling to another doctor at the same time ignores the original booking", f =>
        {
            var original = f.Book(2, null);
            var replacement = f.Appointments.RescheduleAppointment(original.Id, 1, Day.AddHours(9));
            Check(original.Status == AppointmentStatus.Cancelled && replacement.Status == AppointmentStatus.Booked && replacement.ProfessionalId == 1, "The original does not conflict with its own replacement");
        });
        Run("Patient overlap validation also works without SQLite", f =>
        {
            var availability = new AvailabilityService(() => Day.AddDays(-1), clinicLocations: new ClinicLocationService());
            availability.ImportAvailability("QA", "One", "Dr", "Family Medicine", Day.AddHours(9), Day.AddHours(10), "QA clinic");
            availability.ImportAvailability("QA", "Two", "Dr", "Family Medicine", Day.AddHours(9), Day.AddHours(10), "QA clinic");
            var patients = new PatientService(availability);
            var patient = patients.RegisterPatient(new PatientRegistrationData("QA", "Patient", new DateTime(2000, 1, 1), "555-0101", null, null));
            var appointments = new AppointmentService(availability);
            var original = appointments.BookAppointment(patient, 1, Day.AddHours(9));
            Reject<InvalidOperationException>(() => appointments.BookAppointment(patient, 2, Day.AddHours(9)));
            var replacement = appointments.RescheduleAppointment(original.Id, 2, Day.AddHours(9));
            Check(original.Status == AppointmentStatus.Cancelled && replacement.Status == AppointmentStatus.Booked, "In-memory rescheduling also ignores its original appointment");
        });
        Run("Database overlap from another app session becomes a helpful error", f =>
        {
            SpareRoom(f);
            var stale = StaleBookingService(f);
            var original = f.Book(2, null);
            var error = Reject<InvalidOperationException>(() => stale.BookAppointment(f.Patients.FindById(1)!, 1, Day.AddHours(9)));
            Check(error.InnerException is SqliteException && error.Message.Contains("already has an appointment"), "Database rejection is translated to a friendly message");
            Check(f.Mapper.FindAll().Count == 1 && stale.GetAppointmentsForPatient(1).Length == 0, "No extra appointment or stale memory entry is created");
            Check(f.Resources.GetAssigned(original).Length == 2, "Original room and ECG remain reserved");
        });
        Run("Concurrent overlap during rescheduling rolls back the original cancellation", f =>
        {
            SpareRoom(f);
            var original = f.Book(2, null);
            var stale = StaleBookingService(f);
            BookAt(f, 10);
            var assigned = f.Resources.GetAssigned(original).Select(r => r.ResourceId).ToArray();
            var error = Reject<InvalidOperationException>(() => stale.RescheduleAppointment(original.Id, 2, Day.AddHours(10)));
            Check(error.InnerException is SqliteException, "Database caught a conflict absent from this session's memory");
            Check(stale.FindById(original.Id).Status == AppointmentStatus.Booked && f.Mapper.FindById(original.Id)!.Status == AppointmentStatus.Booked, "Original remains booked in memory and SQLite");
            Check(f.Mapper.FindAll().Count == 2 && f.Resources.GetAssigned(original).Select(r => r.ResourceId).SequenceEqual(assigned), "No replacement or changed reservations remain");
            CheckDatabaseIntegrity(f);
        });
        Run("Concurrent professional conflict also reports a useful message", f =>
        {
            SpareRoom(f);
            var stale = StaleBookingService(f);
            f.Appointments.BookAppointment(f.Patients.FindById(2)!, 1, Day.AddHours(9));
            var error = Reject<InvalidOperationException>(() => stale.BookAppointment(f.Patients.FindById(1)!, 1, Day.AddHours(9)));
            Check(error.InnerException is SqliteException && error.Message.Contains("patient or professional"), "Fallback accurately covers both database overlap rules");
            Check(f.Mapper.FindAll().Count == 1, "Conflicting professional booking is not saved");
        });
    }

    private static void SpareRoom(Fixture f) => f.Resources.Create("Spare QA room", ResourceType.ExaminationRoom, 1);

    private static AppointmentService StaleBookingService(Fixture f) =>
        ReloadCalendarServices(f, withResources: true).Appointments;
}
