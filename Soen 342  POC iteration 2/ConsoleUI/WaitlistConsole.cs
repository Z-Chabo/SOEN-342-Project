using System;
using System.Globalization;
using System.Linq;

public partial class Program
{
    private static void OfferWaitlist(AvailabilityService availability, WaitlistService waitlist, Patient patient)
    {
        Console.WriteLine("\nNo suitable appointment slots are available for that request.");
        while (true)
        {
            string answer = ReadRequired("Would you like to join the waitlist? (y/n): ");
            if (answer.Equals("n", StringComparison.OrdinalIgnoreCase)) return;
            if (answer.Equals("y", StringComparison.OrdinalIgnoreCase)) break;
            Console.WriteLine("Enter y or n.");
        }
        Console.WriteLine("\nWhat are you waiting for?\n  1. A specific professional\n  2. A specialty\n  3. Any professional during a date range\n");
        while (true)
        {
            string choice = ReadRequired("Choose a request type: ");
            WaitlistEntry entry;
            if (choice == "1")
            {
                var professionals = availability.SearchProfessionalsByName("");
                if (professionals.Length == 0)
                {
                    Console.WriteLine("No professionals are registered, so a professional-specific request cannot be added.");
                    return;
                }
                Console.WriteLine("\nProfessionals:\n");
                foreach (var professional in professionals)
                    Console.WriteLine($"  ID: {professional.Id}  |  {professional.Title} {professional.FirstName} {professional.LastName}  |  {professional.Specialty}");
                int id;
                while (!int.TryParse(ReadRequired("Professional ID: "), out id) ||
                       !professionals.Any(p => p.Id == id))
                    Console.WriteLine("Enter a Professional ID from the list.");
                entry = waitlist.Add(patient, WaitlistRequestType.Professional, professionalId: id);
            }
            else if (choice == "2")
            {
                string specialty = ReadRequired("Specialty: ");
                entry = waitlist.Add(patient, WaitlistRequestType.Specialty, specialty: specialty);
            }
            else if (choice == "3")
            {
                DateTime start = ReadDate("Start date");
                DateTime end;
                while (true)
                {
                    end = ReadDate("End date");
                    if (end.Date >= start.Date) break;
                    Console.WriteLine("End date must be the same as or later than the start date.");
                }
                entry = waitlist.Add(patient, WaitlistRequestType.DateRange, startDate: start, endDate: end);
            }
            else
            {
                Console.WriteLine("Choose 1, 2, or 3.");
                continue;
            }
            Console.WriteLine($"\nAdded {patient.Name} to the waitlist at position {entry.QueuePosition}.\n");
            return;
        }
    }

    private static void ShowWaitlist(WaitlistService waitlist, AvailabilityService availability)
    {
        var entries = waitlist.GetAll();
        Console.WriteLine("\n--- Waitlist ---\n");
        if (entries.Length == 0)
        {
            Console.WriteLine("The waitlist is empty.\n");
            return;
        }
        foreach (var entry in entries)
        {
            string request = entry.RequestType switch
            {
                WaitlistRequestType.Professional => availability.FindProfessionalById(entry.ProfessionalId!.Value) is { } p
                    ? $"Professional: {p.Title} {p.FirstName} {p.LastName}"
                    : $"Professional ID: {entry.ProfessionalId}",
                WaitlistRequestType.Specialty => $"Specialty: {entry.Specialty}",
                _ => $"Date range: {entry.StartDate:yyyy-MM-dd} to {entry.EndDate:yyyy-MM-dd}"
            };
            Console.WriteLine($"  Position {entry.QueuePosition}  |  Entry ID: {entry.Id}  |  Patient: {entry.Patient.Name}");
            Console.WriteLine($"    Request: {request}\n");
        }
    }

    private static void ChangeWaitlistPosition(WaitlistService waitlist, AvailabilityService availability)
    {
        ShowWaitlist(waitlist, availability);
        var entries = waitlist.GetAll();
        if (entries.Length == 0) return;
        int id = ReadPositiveInteger("Waitlist entry ID to move: ");
        int position = ReadPositiveInteger($"New position (1-{entries.Length}): ");
        waitlist.ChangePriority(id, position);
        Console.WriteLine("\nWaitlist order updated.\n");
    }

    private static void RemoveWaitlistEntry(WaitlistService waitlist)
    {
        var entries = waitlist.GetAll();
        if (entries.Length == 0)
        {
            Console.WriteLine("\nThe waitlist is empty.\n");
            return;
        }
        Console.WriteLine("\n--- Remove a waitlist entry ---\n");
        foreach (var entry in entries)
            Console.WriteLine($"  Position {entry.QueuePosition}  |  Entry ID: {entry.Id}  |  Patient: {entry.Patient.Name}");
        int id = ReadPositiveInteger("Waitlist entry ID to remove: ");
        waitlist.Remove(id);
        Console.WriteLine("\nWaitlist entry removed and queue positions updated.\n");
    }
}
