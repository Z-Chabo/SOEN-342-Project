using System;
using System.Collections.Generic;
using System.Linq;

public sealed class ClinicLocationService
{
    private readonly object sync = new();
    private readonly ClinicLocationMapper? mapper;
    private readonly List<ClinicLocation> locations = new();
    private readonly List<ProfessionalClinicLocation> associations = new();

    public ClinicLocationService(ClinicLocationMapper? mapper = null)
    {
        this.mapper = mapper;
        if (mapper is not null)
        {
            locations.AddRange(mapper.FindAll());
            associations.AddRange(mapper.FindAssociations());
        }
    }

    public ClinicLocation[] GetAll() 
    {
        lock (sync) return locations.OrderBy(location => location.Name).ThenBy(location => location.Id).ToArray();
    }

    public ClinicLocation? FindById(int id)
    {
        lock (sync) return locations.FirstOrDefault(location => location.Id == id);
    }

    public ClinicLocation RegisterOrFind(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Clinic name is required.", nameof(name));
        string cleanName = name.Trim();
        lock (sync)
        {
            ClinicLocation? existing = locations.FirstOrDefault(location =>
                string.Equals(location.Name, cleanName, StringComparison.OrdinalIgnoreCase));
            if (existing is not null) return existing;
            ClinicLocation created = mapper is null
                ? new ClinicLocation { Id = locations.Select(location => location.Id).DefaultIfEmpty().Max() + 1, Name = cleanName }
                : mapper.Save(cleanName);
            locations.Add(created);
            return created;
        }
    }

    public ClinicLocation[] GetForProfessional(int professionalId)
    {
        if (professionalId <= 0) throw new ArgumentOutOfRangeException(nameof(professionalId));
        lock (sync)
        {
            var clinicIds = associations.Where(association => association.ProfessionalId == professionalId)
                .Select(association => association.ClinicLocationId).ToHashSet();
            return locations.Where(location => clinicIds.Contains(location.Id))
                .OrderBy(location => location.Name).ThenBy(location => location.Id).ToArray();
        }
    }

    public bool IsAssociated(int professionalId, int clinicLocationId)
    {
        lock (sync) return associations.Any(association => association.ProfessionalId == professionalId &&
            association.ClinicLocationId == clinicLocationId);
    }

    public void AssociateProfessional(int professionalId, int clinicLocationId)
    {
        if (professionalId <= 0) throw new ArgumentOutOfRangeException(nameof(professionalId));
        lock (sync)
        {
            if (!locations.Any(location => location.Id == clinicLocationId))
                throw new ArgumentException("Clinic location was not found.", nameof(clinicLocationId));
            if (associations.Any(association => association.ProfessionalId == professionalId &&
                association.ClinicLocationId == clinicLocationId)) return;
            mapper?.AssociateProfessional(professionalId, clinicLocationId);
            associations.Add(new ProfessionalClinicLocation(professionalId, clinicLocationId));
        }
    }
}
