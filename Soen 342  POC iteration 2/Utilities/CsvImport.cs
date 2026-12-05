using System;
using System.IO;
using System.Globalization;
using System.Linq;
using Microsoft.VisualBasic.FileIO;

public static class CsvImport
{
    public static void importFromCSV(AvailabilityService service)
    {
        Console.WriteLine("\n--- Import availability from CSV ---\n");
        using StreamReader? sourceFile = Open();
        if (sourceFile is null) return;
        int imported = 0, skipped = 0, lastAvailabilityId = 0;
        try
        {
            using var parser = new TextFieldParser(sourceFile);
            parser.SetDelimiters(",");
            parser.HasFieldsEnclosedInQuotes = true;
            string[] expected = { "Professional ID", "First Name", "Last Name", "Title", "Specialty", "Date", "Start", "End", "Clinic Name" };
            var header = parser.ReadFields();
            if (header is null || !header.SequenceEqual(expected, StringComparer.OrdinalIgnoreCase))
            {
                Console.WriteLine("Expected CSV columns: " + string.Join(",", expected));
                return;
            }
            while (!parser.EndOfData)
            {
                long line = parser.LineNumber;
                try
                {
                    var fields = parser.ReadFields();
                    if (fields is null || fields.Length != 9 || fields.Any(string.IsNullOrWhiteSpace))
                        throw new FormatException("Expected nine non-empty fields.");
                    if (!int.TryParse(fields[0], out int professionalId) || professionalId <= 0)
                        throw new FormatException("Professional ID must be a positive whole number.");
                    DateTime start = DateTime.ParseExact(fields[5] + " " + fields[6],
                        "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                    DateTime end = DateTime.ParseExact(fields[5] + " " + fields[7],
                        "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                    lastAvailabilityId = service.ImportAvailability(professionalId, fields[1], fields[2],
                        fields[3], fields[4], start, end, fields[8]).Id;
                    imported++;
                }
                catch (Exception error) when (error is FormatException || error is ArgumentException ||
                    error is InvalidOperationException || error is MalformedLineException)
                {
                    skipped++;
                    Console.WriteLine($"  Skipped line {line}: {error.Message}");
                }
            }
        }
        catch (Exception error) when (error is IOException || error is MalformedLineException)
        {
            Console.WriteLine($"Could not finish reading CSV: {error.Message}");
        }
        if (imported > 0) AuditService.Record("Imported availability CSV ending with availability", lastAvailabilityId);
        Console.WriteLine($"\nCSV import complete.\nImported rows: {imported}\nSkipped rows: {skipped}\n");
    }

    public static StreamReader? Open()
    {
        Console.WriteLine("\nSelect a CSV file to import.\n");
        while (true)
        {
            Console.Write("Enter the CSV file name from Data (or a full path): ");
            string? input = Console.ReadLine();
            if (input is null) return null;

            if (string.IsNullOrWhiteSpace(input))
            {
                Console.WriteLine("A file name is required.");
                continue;
            }

            string path = input.Trim().Trim('"');
            if (Path.GetFileName(path) == path)
            {
                string dataPath = Path.Combine(AppContext.BaseDirectory, "Data", path);
                if (File.Exists(dataPath)) path = dataPath;
            }
            if (!File.Exists(path))
            {
                Console.WriteLine($"File not found: {path}");
                continue;
            }

            try
            {
                return new StreamReader(path);
            }
            catch (Exception exception) when (
                exception is UnauthorizedAccessException || exception is IOException)
            {
                Console.WriteLine($"Could not open file: {exception.Message}");
            }
        }
    }
}
