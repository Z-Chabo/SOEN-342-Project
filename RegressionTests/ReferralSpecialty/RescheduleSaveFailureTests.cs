using Microsoft.Data.Sqlite;

internal static partial class ReferralSpecialtyTests
{
    private const string RescheduleSaveFailureMessage =
        "Could not reschedule the appointment. Your original booking and resource reservations have been kept. Please try again.";

    private static void RunRescheduleSaveFailureChecks()
    {
        foreach (string failure in new[] { "cancellation", "replacement", "allocation", "commit" })
            Run($"Reschedule {failure} failure preserves original and allows retry", f =>
            {
                var original = f.Book(2, null);
                var assigned = f.Resources.GetAssigned(original).Select(r => r.ResourceId).ToArray();
                int equipmentId = f.Resources.GetAssigned(original).Single(r => r.Type == ResourceType.Equipment).ResourceId;
                using (var connection = f.Database.CreateConnection())
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = failure switch
                    {
                        "cancellation" => $"""
                            CREATE TRIGGER QA_FailReschedule BEFORE UPDATE OF Status ON Appointments
                            WHEN OLD.Id={original.Id} AND NEW.Status=1
                            BEGIN SELECT RAISE(ABORT,'QA simulated cancellation failure'); END;
                            """,
                        "replacement" => """
                            CREATE TRIGGER QA_FailReschedule BEFORE INSERT ON Appointments
                            BEGIN SELECT RAISE(ABORT,'QA simulated replacement failure'); END;
                            """,
                        "allocation" => $"""
                            CREATE TRIGGER QA_FailReschedule BEFORE INSERT ON AppointmentResource
                            WHEN NEW.ResourceId={equipmentId}
                            BEGIN SELECT RAISE(ABORT,'QA simulated allocation failure'); END;
                            """,
                        _ => """
                            CREATE TABLE QA_DeferredFailure (
                                ProfessionalId INTEGER NOT NULL REFERENCES MedicalProfessionals(Id)
                                DEFERRABLE INITIALLY DEFERRED
                            );
                            CREATE TRIGGER QA_FailReschedule AFTER INSERT ON Appointments
                            BEGIN INSERT INTO QA_DeferredFailure VALUES(999); END;
                            """
                    };
                    command.ExecuteNonQuery();
                }

                var error = Reject<InvalidOperationException>(() =>
                    f.Appointments.RescheduleAppointment(original.Id, 2, Day.AddHours(10)));
                Check(error.Message == RescheduleSaveFailureMessage && error.InnerException is SqliteException,
                    "A friendly message preserves the underlying database error for diagnostics");
                Check(original.Status == AppointmentStatus.Booked && f.Mapper.FindById(original.Id)!.Status == AppointmentStatus.Booked,
                    "Original remains booked in memory and SQLite");
                Check(f.Mapper.FindAll().Count == 1 && f.Appointments.GetAppointmentsForPatient(1).Length == 1,
                    "No replacement remains in SQLite or memory");
                Check(f.Mapper.FindById(original.Id)!.Start == Day.AddHours(9), "Original time is unchanged");
                Check(f.Resources.GetAssigned(original).Select(r => r.ResourceId).SequenceEqual(assigned),
                    "Original room and equipment assignments are unchanged");
                Check(f.Resources.GetAssigned(original).All(r => !f.Resources.IsFree(r, original.Start, original.End)),
                    "Original resources remain reserved");
                Check(f.Resources.GetForClinic(1).All(r => f.Resources.IsFree(r, Day.AddHours(10), Day.AddHours(11))),
                    "Failed replacement leaves no resource reservations");
                CheckDatabaseIntegrity(f);

                using (var connection = f.Database.CreateConnection())
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = "DROP TRIGGER QA_FailReschedule;";
                    command.ExecuteNonQuery();
                }
                var replacement = f.Appointments.RescheduleAppointment(original.Id, 2, Day.AddHours(10));
                Check(original.Status == AppointmentStatus.Cancelled && replacement.Status == AppointmentStatus.Booked && f.Mapper.FindAll().Count == 2,
                    "Retry succeeds after the temporary fault is removed");
            });

        Run("Reschedule resource validation keeps its specific message", f =>
        {
            var original = f.Book(1, null);
            using (var connection = f.Database.CreateConnection())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "DELETE FROM Resources WHERE Type='Equipment';";
                command.ExecuteNonQuery();
            }
            var error = Reject<InvalidOperationException>(() =>
                f.Appointments.RescheduleAppointment(original.Id, 2, Day.AddHours(10)));
            Check(error.Message == "No ECG machine is available at this clinic and time." && error.InnerException is null,
                "Resource validation is not replaced by a database failure message");
            Check(original.Status == AppointmentStatus.Booked && f.Mapper.FindById(original.Id)!.Status == AppointmentStatus.Booked && f.Mapper.FindAll().Count == 1,
                "Unavailable resources leave original booking intact");
        });
    }
}
