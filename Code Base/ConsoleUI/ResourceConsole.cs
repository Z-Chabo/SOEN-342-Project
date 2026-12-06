using System;

public partial class Program
{
    private static void ManageResources(ResourceService resources, AppointmentService appointments,
        AvailabilityService availability)
    {
        Console.WriteLine("1. Create resource\n2. List clinic resources\n3. Check availability\n4. View/change appointment resources");
        string choice = ReadRequired("Selection: ");
        if (choice == "4")
        {
            var appointment = appointments.FindById(ReadPositiveInteger("Appointment ID: "));
            foreach (var r in resources.GetAssigned(appointment))
                Console.WriteLine($"{r.ResourceId}: {r.Name} ({r.Type})");
            string? action = ReadOptional("Add or remove (blank to return): ");
            if (action is null) return;
            if (action.Equals("add", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var r in resources.GetForClinic(appointment.ClinicLocationId))
                    Console.WriteLine($"{r.ResourceId}: {r.Name} ({r.Type})");
                resources.Add(appointment, ReadPositiveInteger("Resource ID: "));
            }
            else if (action.Equals("remove", StringComparison.OrdinalIgnoreCase))
                resources.Remove(appointment, ReadPositiveInteger("Resource ID: "));
            else throw new ArgumentException("Enter add or remove.");
            Console.WriteLine("Resources updated."); return;
        }
        foreach (var clinic in availability.GetClinicLocations()) Console.WriteLine($"{clinic.Id}: {clinic.Name}");
        int clinicId = ReadPositiveInteger("Clinic ID: ");
        if (availability.FindClinicLocationById(clinicId) is null) throw new ArgumentException("Clinic was not found.");
        if (choice == "1")
        {
            Console.WriteLine("Equipment names used by automatic booking: ECG machine, Dermatoscope, Examination table, Infant scale.");
            string name = ReadRequired("Resource name: ");
            string input = ReadRequired("Type (ExaminationRoom, Equipment, HumanResource): ");
            if (!Enum.TryParse<ResourceType>(input, true, out var type) || !Enum.IsDefined(type))
                throw new ArgumentException("Choose a listed resource type.");
            var created = resources.Create(name, type, clinicId);
            Console.WriteLine($"Created resource {created.ResourceId}."); return;
        }
        DateTime start = default, end = default;
        if (choice == "3")
        {
            start = ReadDate().Add(ReadTime("Start time"));
            end = start.Date.Add(ReadTime("End time"));
            if (end <= start) throw new ArgumentException("End must be after start.");
        }
        else if (choice != "2") throw new ArgumentException("Choose an option from 1 to 4.");
        foreach (var resource in resources.GetForClinic(clinicId))
        {
            string status = choice == "3" ? (resources.IsFree(resource, start, end) ? "Free" : "Booked") : "";
            Console.WriteLine($"{resource.ResourceId}: {resource.Name} ({resource.Type}) {status}");
        }
    }
}
