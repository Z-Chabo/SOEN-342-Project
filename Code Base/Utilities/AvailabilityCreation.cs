using System;
using System.Globalization;
using System.Linq;

public static class AvailabilityCreation
{
    public static void MakeAvailability(AvailabilityService service)
    {
        try
        {
            Console.Write("Professional ID: ");
            int professionalId = int.Parse(Console.ReadLine()!);

            Console.Write("Start date (yyyy-MM-dd): ");
            DateTime startDate = DateTime.ParseExact(
                Console.ReadLine()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);

            Console.Write("End date (yyyy-MM-dd): ");
            DateTime endDate = DateTime.ParseExact(
                Console.ReadLine()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);

            Console.Write("Weekdays (e.g. Monday,Wednesday): ");
            string? weekdays = Console.ReadLine();
            if (weekdays == null) return;
            DayOfWeek[] days = weekdays.Split(',')
                .Select(day => Enum.Parse<DayOfWeek>(day.Trim(), true))
                .ToArray();

            Console.Write("Daily start time (HH:mm): ");
            TimeSpan startTime = TimeOnly.ParseExact(
                Console.ReadLine()!, "HH:mm", CultureInfo.InvariantCulture).ToTimeSpan();

            Console.Write("Daily end time (HH:mm): ");
            TimeSpan endTime = TimeOnly.ParseExact(
                Console.ReadLine()!, "HH:mm", CultureInfo.InvariantCulture).ToTimeSpan();

            Console.Write("Slot duration in minutes: ");
            int minutes = int.Parse(Console.ReadLine()!);

            // Call the existing availability logic.
            var slots = service.CreateRepeatingAvailability(
                professionalId, startDate, endDate, days,
                startTime, endTime, TimeSpan.FromMinutes(minutes));

            Console.WriteLine($"Created {slots.Count} availability slots.");
            foreach (var slot in slots)
            {
                Console.WriteLine($"{slot.Start:yyyy-MM-dd HH:mm} - {slot.End:HH:mm}");
            }
        }
        catch (Exception error) when (
            error is FormatException || error is OverflowException ||
            error is ArgumentException || error is InvalidOperationException)
        {
            Console.WriteLine($"Could not create availability: {error.Message}");
        }
    }
}
