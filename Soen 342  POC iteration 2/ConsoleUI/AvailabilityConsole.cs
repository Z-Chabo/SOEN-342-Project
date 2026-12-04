using System;
using System.Globalization;
using System.Linq;

public partial class Program
{
    private static void ShowDoctorAvailabilities(AvailabilityService availability, UserAccount user)
    {
        if (user.ProfessionalId is not int professionalId)
            throw new InvalidOperationException("This doctor account is not linked to a professional record.");
        var professional = availability.FindProfessionalById(professionalId);
        var slots = availability.GetAvailabilitiesForProfessional(professionalId);
        if (slots.Count == 0)
        {
            Console.WriteLine("You have no availabilities.");
            return;
        }
        string name = professional is null ? user.FullName :
            $"{professional.Title} {professional.FirstName} {professional.LastName}";
        Console.WriteLine($"\n--- Your upcoming availabilities ({name}) ---\n");
        bool found = false;
        foreach (DateTime date in slots.Select(slot => slot.Start.Date).Distinct().OrderBy(date => date))
        {
            var availableStarts = availability.SearchAvailability(professionalId, date).ToHashSet();
            foreach (var slot in slots.Where(slot => slot.Start.Date == date && availableStarts.Contains(slot.Start)))
            {
                Console.WriteLine($"  {slot.Start:yyyy-MM-dd HH:mm} - {slot.End:HH:mm}");
                found = true;
            }
        }
        if (!found) Console.WriteLine("You have no future unbooked availabilities.");
    }

    private static bool HasAvailability(AvailabilityService service)
    {
        if (service.State.Availabilities.Count > 0) return true;
        Console.WriteLine("No future availability is currently listed.");
        return false;
    }

    private static void ChooseAvailabilityType(AvailabilityService service)
    {
        Console.WriteLine("\n--- Create availability ---\n");
        while (true)
        {
            string choice = ReadRequired("Availability type (1 = individual slot, 2 = repeating schedule): ");
            if (choice == "1") { CreateAvailability(service); return; }
            if (choice == "2") { MakeAvailability(service); return; }
            Console.WriteLine("Select 1 or 2.");
        }
    }

    private static void MakeAvailability(AvailabilityService service)
    {
        Console.WriteLine("\n--- Create a repeating schedule ---\n");
        int professionalId;
        while (!int.TryParse(ReadRequired("Professional ID: "), out professionalId) || professionalId <= 0)
            Console.WriteLine("Enter a positive numeric professional ID.");
        DateTime startDate = ReadDate("Start date");
        DateTime endDate = ReadDate("End date");
        DayOfWeek[] days;
        while (true)
        {
            string[] names = ReadRequired("Weekdays (e.g. Monday,Wednesday): ").Split(',');
            var parsedDays = new System.Collections.Generic.List<DayOfWeek>();
            bool valid = names.Length > 0;
            foreach (string name in names)
            {
                if (!Enum.TryParse(name.Trim(), true, out DayOfWeek day) || !Enum.IsDefined(day))
                {
                    valid = false;
                    break;
                }
                parsedDays.Add(day);
            }
            if (valid) { days = parsedDays.ToArray(); break; }
            Console.WriteLine("Enter valid weekday names separated by commas.");
        }
        TimeSpan startTime = ReadTime("Daily start time");
        TimeSpan endTime = ReadTime("Daily end time");
        int minutes;
        while (!int.TryParse(ReadRequired("Slot duration in minutes: "), out minutes) || minutes <= 0)
            Console.WriteLine("Enter a positive whole number of minutes.");
        var slots = service.CreateRepeatingAvailability(professionalId, startDate, endDate,
            days, startTime, endTime, TimeSpan.FromMinutes(minutes));
        Console.WriteLine($"\nCreated {slots.Count} availability slots:\n");
        foreach (var slot in slots)
            Console.WriteLine($"  {slot.Start:yyyy-MM-dd HH:mm} - {slot.End:HH:mm}");
        Console.WriteLine();
    }

    private static void CreateAvailability(AvailabilityService service)
    {
        Console.WriteLine("\n--- Create an availability slot ---\n");
        string firstName = ReadRequired("Professional first name: ");
        string lastName = ReadRequired("Professional last name: ");
        string title = ReadRequired("Title: ");
        string specialty = ReadRequired("Specialty: ");
        DateTime date = ReadDate();
        TimeSpan start = ReadTime("Start time");
        TimeSpan end = ReadTime("End time");
        service.ImportAvailability(firstName, lastName, title, specialty, date.Add(start), date.Add(end));
        Console.WriteLine("\nAvailability created.\n");
    }

    private static void ShowAllAvailability(AvailabilityService service)
    {
        if (!HasAvailability(service)) return;
        Console.WriteLine("\n--- Future availability by professional ---\n");
        foreach (var group in service.GetAllAvailabilities()
            .GroupBy(item => item.Slot.ProfessionalId).OrderBy(group => group.Key))
        {
            var professional = group.First().Professional;
            Console.WriteLine(professional is null
                ? $"\n  Professional ID: {group.Key}"
                : $"\n  {professional.Title} {professional.FirstName} {professional.LastName} ({professional.Specialty}) — ID: {group.Key}");
            bool found = false;
            foreach (var date in group.Select(item => item.Slot.Start.Date).Distinct().OrderBy(date => date))
            {
                var availableStarts = service.SearchAvailability(group.Key, date).ToHashSet();
                foreach (var item in group.Where(item => availableStarts.Contains(item.Slot.Start))
                    .OrderBy(item => item.Slot.Start))
                {
                    Console.WriteLine($"  {item.Slot.Start:yyyy-MM-dd HH:mm} - {item.Slot.End:yyyy-MM-dd HH:mm}");
                    found = true;
                }
            }
            if (!found) Console.WriteLine("  No future available slots.");
            Console.WriteLine();
        }
    }

    private static bool TrySelectAvailableSlot(AvailabilityService availability,
        out int professionalId, out DateTime requestedTime,
        string heading = "Choose an appointment")
    {
        professionalId = 0;
        requestedTime = default;
        Console.WriteLine($"\n--- {heading} ---\n");
        var professionals = availability.SearchProfessionalsByName("")
            .Select(p => (p.Id, Professional: (MedicalProfessional?)p)).ToList();
        if (professionals.Count == 0)
        {
            Console.WriteLine("No professionals are registered yet.");
            return false;
        }
        Console.WriteLine("Professionals:\n");
        for (int i = 0; i < professionals.Count; i++)
        {
            var (id, professional) = professionals[i];
            Console.WriteLine(professional is null
                ? $"{i + 1}. Professional ID: {id}"
                : $"{i + 1}. {professional.Title} {professional.FirstName} {professional.LastName} ({professional.Specialty}) - ID: {id}");
        }
        Console.WriteLine();
        int professionalOption;
        while (!int.TryParse(ReadRequired("Choose a professional (option number): "), out professionalOption) ||
               professionalOption < 1 || professionalOption > professionals.Count)
            Console.WriteLine("Enter one of the listed option numbers.");
        professionalId = professionals[professionalOption - 1].Id;
        var professionalSlots = availability.GetAvailabilitiesForProfessional(professionalId);
        Console.WriteLine("\nUpcoming available slots for this professional:\n");
        bool hasUpcomingSlot = false;
        foreach (DateTime availableDate in professionalSlots.Select(slot => slot.Start.Date)
            .Distinct().OrderBy(date => date))
        {
            var availableStarts = availability.SearchAvailability(professionalId, availableDate).ToHashSet();
            foreach (var slot in professionalSlots.Where(slot => slot.Start.Date == availableDate &&
                         availableStarts.Contains(slot.Start)))
            {
            Console.WriteLine($"  {slot.Start:yyyy-MM-dd HH:mm} - {slot.End:HH:mm}");
                hasUpcomingSlot = true;
            }
        }
        if (!hasUpcomingSlot)
        {
            Console.WriteLine("This professional has no upcoming available slots.");
            return false;
        }
        Console.WriteLine();
        DateTime date = ReadDate();
        var slots = availability.SearchAvailability(professionalId, date);
        if (slots.Count == 0)
        {
            Console.WriteLine("No available slots for this professional on the selected date.");
            return false;
        }
        Console.WriteLine("\nAvailable times on the selected date:\n");
        for (int i = 0; i < slots.Count; i++)
        {
            var slot = availability.State.Availabilities.Single(a =>
                a.ProfessionalId == professionals[professionalOption - 1].Id && a.Start == slots[i]);
            Console.WriteLine($"{i + 1}. {slot.Start:HH:mm} - {slot.End:HH:mm}");
        }
        int selection;
        while (!int.TryParse(ReadRequired("\nChoose a new appointment slot number: "), out selection) || selection < 1 || selection > slots.Count)
            Console.WriteLine("Enter one of the listed slot numbers.");
        requestedTime = slots[selection - 1];
        return true;
    }
}
