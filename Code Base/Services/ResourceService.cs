using System;
using System.Linq;
using Microsoft.Data.Sqlite;

public sealed class ResourceService
{
    private readonly ResourceGateway gateway;
    private readonly AvailabilityService availability;
    public ResourceService(ResourceGateway gateway, AvailabilityService availability)
    { this.gateway = gateway; this.availability = availability; }

    public Resource Create(string name, ResourceType type, int clinicId)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Resource name is required.");
        if (!Enum.IsDefined(type)) throw new ArgumentException("Invalid resource type.");
        if (availability.FindClinicLocationById(clinicId) is null) throw new ArgumentException("Clinic was not found.");
        var created = gateway.Insert(name.Trim(), type, clinicId);
        AuditService.Record("Created resource", created.ResourceId);
        return created;
    }
    public Resource[] GetForClinic(int clinicId) => gateway.Select(clinicId).ToArray();
    public Resource[] GetAssigned(Appointment appointment) => gateway.Select(appointment.ClinicLocationId, appointment.Id).ToArray();
    public bool IsFree(Resource resource, DateTime start, DateTime end)
    {
        if (end <= start) throw new ArgumentException("End must be after start.");
        return gateway.IsFree(resource.ResourceId, start, end);
    }

    // Each equipment name is a simple category shared by interchangeable units.
    public static string? RequiredEquipment(string specialty) => specialty.Trim().ToLowerInvariant() switch
    {
        "cardiology" => "ECG machine", "dermatology" => "Dermatoscope",
        "orthopedics" => "Examination table", "pediatrics" => "Infant scale", _ => null
    };

    public Appointment SaveBooking(Appointment appointment, AppointmentMapper mapper, Appointment? original = null)
    {
        Appointment booked;
        try
        {
            booked = gateway.InTransaction((db, tx) =>
            {
                var manual = original is null ? Array.Empty<Resource>() :
                    gateway.SelectManual(original.Id, db, tx).ToArray();
                var free = gateway.Select(appointment.ClinicLocationId, connection: db, transaction: tx)
                    .Where(r => gateway.IsFree(r.ResourceId, appointment.Start, appointment.End, original?.Id, db, tx)).ToArray();
                var room = free.FirstOrDefault(r => r.Type == ResourceType.ExaminationRoom)
                    ?? throw new InvalidOperationException("No examination room is available at this clinic and time.");
                string specialty = availability.FindProfessionalById(appointment.ProfessionalId)?.Specialty ?? "";
                string? equipmentName = RequiredEquipment(specialty);
                Resource? equipment = equipmentName is null ? null : free.FirstOrDefault(r => r.Type == ResourceType.Equipment && r.Name.Equals(equipmentName, StringComparison.OrdinalIgnoreCase));
                if (equipmentName is not null && equipment is null)
                    throw new InvalidOperationException($"No {equipmentName} is available at this clinic and time.");
                var allocatedIds = new System.Collections.Generic.HashSet<int> { room.ResourceId };
                if (equipment is not null) allocatedIds.Add(equipment.ResourceId);
                var transferred = new System.Collections.Generic.List<Resource>();
                foreach (var extra in manual)
                {
                    Resource? replacement = free.FirstOrDefault(r =>
                        !allocatedIds.Contains(r.ResourceId) && r.Type == extra.Type &&
                        (r.ResourceId == extra.ResourceId ||
                         (appointment.ClinicLocationId != original!.ClinicLocationId &&
                          r.Name.Equals(extra.Name, StringComparison.OrdinalIgnoreCase))));
                    if (replacement is null)
                        throw new InvalidOperationException($"No available {extra.Name} is available for the rescheduled appointment.");
                    allocatedIds.Add(replacement.ResourceId);
                    transferred.Add(replacement);
                }
                // The old booking is cancelled inside the transaction so its slot/resources can be reused.
                if (original is not null)
                {
                    original.Status = AppointmentStatus.Cancelled;
                    try { mapper.Save(original, db, tx); }
                    finally { original.Status = AppointmentStatus.Booked; }
                }
                var saved = mapper.Save(appointment, db, tx);
                gateway.Allocate(saved.Id, room.ResourceId, db, tx, automatic: true);
                if (equipment is not null) gateway.Allocate(saved.Id, equipment.ResourceId, db, tx, automatic: true);
                foreach (var extra in transferred)
                    gateway.Allocate(saved.Id, extra.ResourceId, db, tx);
                return saved;
            });
        }
        catch (SqliteException error) when (original is not null)
        {
            // InTransaction has disposed the failed transaction and rolled it
            // back before this user-facing error reaches the console.
            throw new InvalidOperationException(
                "Could not reschedule the appointment. Your original booking and resource reservations have been kept. Please try again.", error);
        }
        foreach (var resource in GetAssigned(booked))
            AuditService.Record($"Assigned resource {resource.ResourceId} to appointment", booked.Id);
        return booked;
    }

    public void Add(Appointment appointment, int resourceId)
    {
        if (appointment.Status != AppointmentStatus.Booked) throw new InvalidOperationException("Only booked appointments can be changed.");
        bool added = gateway.InTransaction((db, tx) =>
        {
            var resource = gateway.Select(appointment.ClinicLocationId, connection: db, transaction: tx).FirstOrDefault(r => r.ResourceId == resourceId)
                ?? throw new ArgumentException("Select a resource from the appointment clinic.");
            if (!gateway.IsFree(resourceId, appointment.Start, appointment.End, appointment.Id, db, tx))
                throw new InvalidOperationException("This resource is already allocated during the appointment.");
            return gateway.Allocate(appointment.Id, resource.ResourceId, db, tx);
        });
        if (added) AuditService.Record($"Assigned resource {resourceId} to appointment", appointment.Id);
    }
    public void Remove(Appointment appointment, int resourceId)
    {
        if (appointment.Status != AppointmentStatus.Booked) throw new InvalidOperationException("Only booked appointments can be changed.");
        if (gateway.Remove(appointment.Id, resourceId) > 0)
            AuditService.Record($"Removed resource {resourceId} from appointment", appointment.Id);
    }
}
