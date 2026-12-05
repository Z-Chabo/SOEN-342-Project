using System;
using System.Globalization;
using System.IO;
using System.Text;

// Presentation: prompts and file I/O stay outside the domain service/gateway.
public static class CalendarExportConsole
{
    public static void Export(AppointmentExportService service)
    {
        Export(service, null);
    }

    public static void ExportForProfessional(AppointmentExportService service, int professionalId)
    {
        if (professionalId <= 0) throw new ArgumentOutOfRangeException(nameof(professionalId));
        Export(service, new AppointmentExportFilter.Professional(professionalId));
    }

    public static void ExportForPatient(AppointmentExportService service, int patientId)
    {
        if (patientId <= 0) throw new ArgumentOutOfRangeException(nameof(patientId));
        Export(service, new AppointmentExportFilter.Patient(patientId));
    }

    private static void Export(AppointmentExportService service, AppointmentExportFilter? presetFilter)
    {
        Console.WriteLine("\n--- Export appointments to iCalendar ---\n");
        AppointmentExportFilter? filter = presetFilter;
        if (filter is null)
            Console.WriteLine("Export appointments by:\n\n  1. Professional\n  2. Patient\n  3. Referral type\n");
        while (filter is null)
        {
            string selection = Read("Selection (1, 2, or 3): ");
            if (selection == "1")
            {
                int id;
                while (!int.TryParse(Read("Professional ID: "), out id) || id <= 0)
                    Console.WriteLine("Enter a positive numeric professional ID.");
                filter = new AppointmentExportFilter.Professional(id);
                break;
            }
            if (selection == "2")
            {
                int id;
                while (!int.TryParse(Read("Patient ID: "), out id) || id <= 0)
                    Console.WriteLine("Enter a positive numeric patient ID.");
                filter = new AppointmentExportFilter.Patient(id);
                break;
            }
            if (selection == "3")
            {
                Console.WriteLine("Available referral specialties:");
                foreach (string specialty in service.GetReferralSpecialties()) Console.WriteLine($"  {specialty}");
                string referral = Read("Referral specialty: ");
                while (string.IsNullOrWhiteSpace(referral))
                {
                    Console.WriteLine("Referral specialty is required.");
                    referral = Read("Referral specialty: ");
                }
                filter = new AppointmentExportFilter.Referral(referral);
                break;
            }
            Console.WriteLine("Select export type 1, 2, or 3.");
        }
        DateTime? startDate = null;
        while (true)
        {
            string date = Read("Start date (yyyy-MM-dd, blank for today): ");
            if (date.Length == 0) break;
            try
            {
                startDate = DateTime.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
                break;
            }
            catch (FormatException) { Console.WriteLine("Enter the date as yyyy-MM-dd, or leave it blank for today."); }
        }
        Console.WriteLine("\nPreparing calendar export...\n");
        var result = service.Export(filter, startDate);
        if (result.AppointmentCount == 0)
        {
            Console.WriteLine("No matching booked appointments. No file created.\n");
            return;
        }

        string path = Read("Destination .ics file name or full path (include file name to create): ").Trim('"');
        while (string.IsNullOrWhiteSpace(path))
        {
            Console.WriteLine("A file name is required.");
            path = Read("Destination .ics file name or full path: ").Trim('"');
        }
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
            if (AuditService.CurrentUserId is int userId) AuditService.Record("Exported iCalendar by user", userId);
            Console.WriteLine($"\nCalendar export complete.\nAppointments: {result.AppointmentCount}\nFile: {Path.GetFullPath(path)}\n");
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is NotSupportedException)
        {
            Console.WriteLine($"\nCould not export calendar: {error.Message}\n");
        }
    }

    private static string Read(string prompt)
    {
        Console.Write(prompt);
        return Console.ReadLine()?.Trim() ?? throw new OperationCanceledException();
    }
}
