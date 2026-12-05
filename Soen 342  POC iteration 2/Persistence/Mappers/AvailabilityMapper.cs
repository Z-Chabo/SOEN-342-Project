using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

/// <summary>Maps Availability objects to and from availability table records.</summary>
public sealed class AvailabilityMapper
{
    private readonly AvailabilityGateway gateway;

    public AvailabilityMapper(AvailabilityGateway gateway) => this.gateway = gateway ??
        throw new ArgumentNullException(nameof(gateway));

    public Availability Save(Availability availability, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(availability);
        long id;
        if (availability.Id == 0)
            id = gateway.Insert(availability.ProfessionalId, availability.Start,
                availability.End, availability.ClinicLocationId, connection, transaction);
        else
        {
            if (gateway.Update(availability.Id, availability.ProfessionalId,
                    availability.Start, availability.End, availability.ClinicLocationId,
                    connection, transaction) == 0)
                throw new InvalidOperationException($"Availability {availability.Id} was not found.");
            id = availability.Id;
        }
        return new Availability
        {
            Id = checked((int)id), ProfessionalId = availability.ProfessionalId,
            Start = availability.Start, End = availability.End,
            ClinicLocationId = availability.ClinicLocationId
        };
    }

    public Availability? FindById(int id, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null)
    {
        AvailabilityRecord? row = gateway.SelectById(id, connection, transaction);
        return row is null ? null : Map(row);
    }

    public IReadOnlyList<Availability> FindByProfessional(int professionalId,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null)
    {
        var results = new List<Availability>();
        foreach (AvailabilityRecord row in gateway.SelectByProfessional(professionalId, connection, transaction))
            results.Add(Map(row));
        return results;
    }

    public IReadOnlyList<Availability> FindAll(SqliteConnection? connection = null,
        SqliteTransaction? transaction = null)
    {
        var results = new List<Availability>();
        foreach (AvailabilityRecord row in gateway.SelectAll(connection, transaction)) results.Add(Map(row));
        return results;
    }

    public int Delete(int id, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null) => gateway.Delete(id, connection, transaction);

    private static Availability Map(AvailabilityRecord row) => new()
    {
        Id = checked((int)row.Id), ProfessionalId = checked((int)row.ProfessionalId),
        Start = row.Start, End = row.End, ClinicLocationId = checked((int)row.ClinicLocationId)
    };
}
