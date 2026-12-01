using System;
using System.Globalization;
using System.IO;
using System.Text;

// Presentation: prompts and file I/O stay outside the domain service/gateway.
public static class CalendarExportConsole
{
    public static void Export(AppointmentExportService service)
    {
        Console.WriteLine("Export appointments by: 1. Professional  2. Patient  3. Referral type");
        AppointmentExportFilter filter = Read("Selection: ") switch
        {
            "1" => new AppointmentExportFilter.Professional(int.Parse(Read("Professional ID: "))),
            "2" => new AppointmentExportFilter.Patient(int.Parse(Read("Patient ID: "))),
            "3" => new AppointmentExportFilter.Referral(Read("Referral type: ")),
            _ => throw new ArgumentException("Select export type 1, 2, or 3.")
        };
        string date = Read("Start date (yyyy-MM-dd, blank for today): ");
        DateTime? startDate = date.Length == 0 ? null
            : DateTime.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var result = service.Export(filter, startDate);
        if (result.AppointmentCount == 0)
        {
            Console.WriteLine("No matching booked appointments. No file created.");
            return;
        }

        string path = Read("Destination .ics file name or full path (include file name to create): ").Trim('"');
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A file name is required.");
        if (!path.EndsWith(".ics", StringComparison.OrdinalIgnoreCase)) path += ".ics";
        try
        {
            bool overwrite = false;
            if (File.Exists(path))
            {
                overwrite = string.Equals(Read("File exists. Overwrite? (y/n): "), "y", StringComparison.OrdinalIgnoreCase);
                if (!overwrite) { Console.WriteLine("Export cancelled."); return; }
            }
            using var stream = new FileStream(path, overwrite ? FileMode.Create : FileMode.CreateNew, FileAccess.Write);
            using var writer = new StreamWriter(stream, new UTF8Encoding(false));
            writer.Write(result.Content);
            Console.WriteLine($"Exported {result.AppointmentCount} appointment(s) to {Path.GetFullPath(path)}.");
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is NotSupportedException)
        {
            Console.WriteLine($"Could not export calendar: {error.Message}");
        }
    }

    private static string Read(string prompt)
    {
        Console.Write(prompt);
        return Console.ReadLine()?.Trim() ?? throw new OperationCanceledException();
    }
}
