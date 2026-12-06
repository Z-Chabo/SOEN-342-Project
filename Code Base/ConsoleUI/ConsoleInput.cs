using System;
using System.Globalization;
using System.Linq;

public partial class Program
{
    private static string ReadRequired(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string? value = Console.ReadLine();
            if (value is null) throw new OperationCanceledException();
            if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
            Console.WriteLine("A value is required. Please try again.");
        }
    }

    private static string? ReadOptional(string prompt)
    {
        Console.Write(prompt);
        string? value = Console.ReadLine();
        if (value is null) throw new OperationCanceledException();
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static DateTime ReadDate(string prompt = "Date")
    {
        while (true)
        {
            try
            {
                return DateTime.ParseExact(ReadRequired(prompt + " (yyyy-M-d): "),
                    new[] { "yyyy-M-d", "yyyy-MM-dd" }, CultureInfo.InvariantCulture,
                    DateTimeStyles.None);
            }
            catch (FormatException)
            {
                Console.WriteLine("Enter the date as yyyy-M-d, for example 3030-7-5.");
            }
        }
    }

    private static TimeSpan ReadTime(string prompt)
    {
        while (true)
        {
            try
            {
                return DateTime.ParseExact(ReadRequired(prompt + " (h:mm AM/PM): "),
                    new[] { "h:mm tt", "hh:mm tt" }, CultureInfo.InvariantCulture,
                    DateTimeStyles.None).TimeOfDay;
            }
            catch (FormatException)
            {
                Console.WriteLine("Enter a 12-hour time with AM or PM, for example 5:30 PM.");
            }
        }
    }

    private static void RunAction(Action action)
    {
        try { action(); }
        catch (OperationCanceledException) { Console.WriteLine("Cancelled."); }
        catch (Exception error) when (error is ArgumentException || error is FormatException ||
            error is InvalidOperationException || error is OverflowException)
        {
            Console.WriteLine(error.Message);
        }
    }

    private static int ReadPositiveInteger(string prompt)
    {
        while (true)
        {
            if (int.TryParse(ReadRequired(prompt), out int value) && value > 0) return value;
            Console.WriteLine("Enter a positive whole number.");
        }
    }
}
