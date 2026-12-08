using Microsoft.Data.Sqlite;

internal static partial class ReferralSpecialtyTests
{
    private const string WaitlistSaveFailureMessage =
        "Could not update the waitlist. The original queue has been kept. Please try again.";

    private static void RunWaitlistAtomicityChecks()
    {
        foreach (bool moveUp in new[] { true, false })
            Run($"Waitlist reorder saves contiguous positions (move up: {moveUp})", f =>
            {
                var (queue, mapper, entries) = CreateWaitlist(f);
                int moved = moveUp ? entries[2].Id : entries[0].Id;
                queue.ChangePriority(moved, moveUp ? 1 : 3);
                int[] expected = moveUp ? new[] { entries[2].Id, entries[0].Id, entries[1].Id } :
                    new[] { entries[1].Id, entries[2].Id, entries[0].Id };
                CheckQueue(queue.GetAll(), expected);
                CheckQueue(mapper.FindAll(), expected);
                CheckQueue(new WaitlistService(new AvailabilityService(), mapper).GetAll(), expected);
            });
        Run("Waitlist no-op keeps the queue unchanged", f =>
        {
            var (queue, mapper, entries) = CreateWaitlist(f);
            var before = QueueSnapshot(queue.GetAll());
            queue.ChangePriority(entries[0].Id, 1);
            Check(before.SequenceEqual(QueueSnapshot(queue.GetAll())) && before.SequenceEqual(QueueSnapshot(mapper.FindAll())), "No-op preserves saved and live entries");
        });
        Run("Invalid waitlist moves leave all records unchanged", f =>
        {
            var (queue, mapper, entries) = CreateWaitlist(f);
            var before = QueueSnapshot(queue.GetAll());
            Reject<ArgumentOutOfRangeException>(() => queue.ChangePriority(entries[0].Id, 0));
            Reject<ArgumentOutOfRangeException>(() => queue.ChangePriority(entries[0].Id, 4));
            Reject<ArgumentException>(() => queue.ChangePriority(999, 1));
            Check(before.SequenceEqual(QueueSnapshot(queue.GetAll())) && before.SequenceEqual(QueueSnapshot(mapper.FindAll())), "Invalid inputs do not mutate memory or SQLite");
        });
        foreach (string failure in new[] { "first", "second", "last", "commit" })
            Run($"Waitlist {failure} reorder write failure rolls back the whole queue", f =>
            {
                var (queue, mapper, entries) = CreateWaitlist(f);
                var before = QueueSnapshot(queue.GetAll());
                int blockedId = failure == "first" ? entries[2].Id : failure == "second" ? entries[0].Id : entries[1].Id;
                InstallWaitlistFailure(f, blockedId, failure == "commit", deleting: false);
                var error = Reject<InvalidOperationException>(() => queue.ChangePriority(entries[2].Id, 1));
                Check(error.Message == WaitlistSaveFailureMessage && error.InnerException is SqliteException, "Failed save has a helpful message and diagnostic cause");
                Check(before.SequenceEqual(QueueSnapshot(queue.GetAll())) && before.SequenceEqual(QueueSnapshot(mapper.FindAll())), "Database rollback and unchanged memory preserve every entry");
                CheckQueue(new WaitlistService(new AvailabilityService(), mapper).GetAll(), entries.Select(e => e.Id).ToArray());
                CheckDatabaseIntegrity(f);
                RemoveWaitlistFailure(f);
                queue.ChangePriority(entries[2].Id, 1);
                CheckQueue(queue.GetAll(), new[] { entries[2].Id, entries[0].Id, entries[1].Id });
                CheckQueue(mapper.FindAll(), new[] { entries[2].Id, entries[0].Id, entries[1].Id });
            });
        foreach (int removedIndex in new[] { 0, 1, 2 })
            Run($"Waitlist removal renumbers survivors atomically (index: {removedIndex})", f =>
            {
                var (queue, mapper, entries) = CreateWaitlist(f);
                queue.Remove(entries[removedIndex].Id);
                var expected = entries.Where((entry, index) => index != removedIndex).Select(entry => entry.Id).ToArray();
                CheckQueue(queue.GetAll(), expected);
                CheckQueue(mapper.FindAll(), expected);
            });
        foreach (string failure in new[] { "delete", "renumber", "commit" })
            Run($"Waitlist removal {failure} failure restores the deleted entry and order", f =>
            {
                var (queue, mapper, entries) = CreateWaitlist(f);
                var before = QueueSnapshot(queue.GetAll());
                InstallWaitlistFailure(f, failure == "delete" ? entries[0].Id : entries[2].Id,
                    failure == "commit", deleting: failure == "delete");
                var error = Reject<InvalidOperationException>(() => queue.Remove(entries[0].Id));
                Check(error.Message == WaitlistSaveFailureMessage && error.InnerException is SqliteException, "Removal reports the failed save");
                Check(before.SequenceEqual(QueueSnapshot(queue.GetAll())) && before.SequenceEqual(QueueSnapshot(mapper.FindAll())), "Entry deletion and every position change roll back together");
                CheckDatabaseIntegrity(f);
                RemoveWaitlistFailure(f);
                queue.Remove(entries[0].Id);
                CheckQueue(queue.GetAll(), new[] { entries[1].Id, entries[2].Id });
                CheckQueue(mapper.FindAll(), new[] { entries[1].Id, entries[2].Id });
            });
        Run("Waitlist reorder and removal still work without persistence", f =>
        {
            var availability = new AvailabilityService();
            var patient = new PatientService(availability).RegisterPatient("Memory QA patient");
            var queue = new WaitlistService(availability);
            var first = queue.Add(patient, WaitlistRequestType.Specialty, specialty: "Family Medicine");
            var second = queue.Add(patient, WaitlistRequestType.Specialty, specialty: "Cardiology");
            queue.ChangePriority(second.Id, 1);
            CheckQueue(queue.GetAll(), new[] { second.Id, first.Id });
            queue.Remove(second.Id);
            CheckQueue(queue.GetAll(), new[] { first.Id });
        });
    }

    private static (WaitlistService Queue, WaitlistMapper Mapper, WaitlistEntry[] Entries) CreateWaitlist(Fixture f)
    {
        var mapper = new WaitlistMapper(new WaitlistGateway(f.Database), new PatientMapper(new PatientGateway(f.Database)));
        var queue = new WaitlistService(f.Availability, mapper);
        return (queue, mapper, new[]
        {
            queue.Add(f.Patients.FindById(1)!, WaitlistRequestType.Professional, professionalId: 2),
            queue.Add(f.Patients.FindById(2)!, WaitlistRequestType.Specialty, specialty: "Family Medicine"),
            queue.Add(f.Patients.FindById(1)!, WaitlistRequestType.DateRange, startDate: Day, endDate: Day.AddDays(1))
        });
    }

    private static string[] QueueSnapshot(IEnumerable<WaitlistEntry> entries) => entries.Select(entry =>
        $"{entry.Id}|{entry.QueuePosition}|{entry.Patient.Id}|{entry.RequestType}|{entry.ProfessionalId}|{entry.Specialty}|{entry.StartDate:yyyy-MM-dd}|{entry.EndDate:yyyy-MM-dd}").ToArray();

    private static void CheckQueue(IReadOnlyList<WaitlistEntry> actual, int[] ids)
    {
        Check(actual.Select(entry => entry.Id).SequenceEqual(ids), "Queue IDs are in the expected order");
        Check(actual.Select(entry => entry.QueuePosition).SequenceEqual(Enumerable.Range(1, ids.Length)), "Positions are consecutive and unique");
    }

    private static void InstallWaitlistFailure(Fixture f, int blockedId, bool commit, bool deleting)
    {
        using var connection = f.Database.CreateConnection();
        using var command = connection.CreateCommand();
        command.CommandText = commit ? $"""
            CREATE TABLE QA_DeferredWaitlistFailure (
                PatientId INTEGER NOT NULL REFERENCES Patients(Id) DEFERRABLE INITIALLY DEFERRED
            );
            CREATE TRIGGER QA_FailWaitlist AFTER UPDATE OF QueuePosition ON WaitlistEntries
            WHEN OLD.Id={blockedId}
            BEGIN INSERT INTO QA_DeferredWaitlistFailure VALUES(999); END;
            """ : $"""
            CREATE TRIGGER QA_FailWaitlist BEFORE {(deleting ? "DELETE" : "UPDATE OF QueuePosition")} ON WaitlistEntries
            WHEN OLD.Id={blockedId}
            BEGIN SELECT RAISE(ABORT,'QA simulated waitlist failure'); END;
            """;
        command.ExecuteNonQuery();
    }

    private static void RemoveWaitlistFailure(Fixture f)
    {
        using var connection = f.Database.CreateConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DROP TRIGGER QA_FailWaitlist;";
        command.ExecuteNonQuery();
    }
}
