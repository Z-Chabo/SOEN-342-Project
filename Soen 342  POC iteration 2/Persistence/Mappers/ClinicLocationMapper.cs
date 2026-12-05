using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

public sealed class ClinicLocationMapper
{
    private readonly ClinicLocationGateway gateway;

    public ClinicLocationMapper(ClinicLocationGateway gateway) => this.gateway = gateway ??
        throw new ArgumentNullException(nameof(gateway));

    public ClinicLocation Save(string name, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Clinic name is required.", nameof(name));
        long id = gateway.InsertOrGet(name.Trim(), connection, transaction);
        return new ClinicLocation { Id = checked((int)id), Name = name.Trim() };
    }

    public IReadOnlyList<ClinicLocation> FindAll(SqliteConnection? connection = null,
        SqliteTransaction? transaction = null)
    {
        var locations = new List<ClinicLocation>();
        foreach (ClinicLocationRecord row in gateway.SelectAll(connection, transaction))
            locations.Add(new ClinicLocation { Id = checked((int)row.Id), Name = row.Name });
        return locations;
    }

    public IReadOnlyList<ProfessionalClinicLocation> FindAssociations(
        SqliteConnection? connection = null, SqliteTransaction? transaction = null)
    {
        var associations = new List<ProfessionalClinicLocation>();
        foreach (ProfessionalClinicLocationRecord row in gateway.SelectAssociations(connection, transaction))
            associations.Add(new ProfessionalClinicLocation(checked((int)row.ProfessionalId),
                checked((int)row.ClinicLocationId)));
        return associations;
    }

    public void AssociateProfessional(int professionalId, int clinicLocationId,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        gateway.AssociateProfessional(professionalId, clinicLocationId, connection, transaction);
}
