using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

/// <summary>Maps MedicalProfessional objects to and from table records.</summary>
public sealed class MedicalProfessionalMapper
{
    private readonly MedicalProfessionalGateway gateway;

    public MedicalProfessionalMapper(MedicalProfessionalGateway gateway) => this.gateway = gateway ??
        throw new ArgumentNullException(nameof(gateway));

    public MedicalProfessional Save(MedicalProfessional professional,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(professional);
        long id;
        if (professional.Id == 0)
            id = gateway.Insert(professional.FirstName, professional.LastName,
                professional.Title, professional.Specialty, connection, transaction);
        else
        {
            if (gateway.Update(professional.Id, professional.FirstName, professional.LastName,
                    professional.Title, professional.Specialty, connection, transaction) == 0)
                throw new InvalidOperationException($"Medical professional {professional.Id} was not found.");
            if (transaction is null) AuditService.Record("Updated professional", professional.Id);
            id = professional.Id;
        }
        return new MedicalProfessional
        {
            Id = checked((int)id), FirstName = professional.FirstName,
            LastName = professional.LastName, Title = professional.Title,
            Specialty = professional.Specialty
        };
    }

    public MedicalProfessional SaveWithId(MedicalProfessional professional,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(professional);
        if (professional.Id <= 0)
            throw new ArgumentOutOfRangeException(nameof(professional), "An explicit positive ID is required.");

        if (gateway.SelectById(professional.Id, connection, transaction) is not null)
            return Save(professional, connection, transaction);

        long id = gateway.InsertWithId(professional.Id, professional.FirstName,
            professional.LastName, professional.Title, professional.Specialty, connection, transaction);
        return Map(new MedicalProfessionalRecord(id, professional.FirstName,
            professional.LastName, professional.Title, professional.Specialty));
    }

    public MedicalProfessional? FindById(int id, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null)
    {
        MedicalProfessionalRecord? row = gateway.SelectById(id, connection, transaction);
        return row is null ? null : Map(row);
    }

    public IReadOnlyList<MedicalProfessional> FindAll(SqliteConnection? connection = null,
        SqliteTransaction? transaction = null)
    {
        var results = new List<MedicalProfessional>();
        foreach (MedicalProfessionalRecord row in gateway.SelectAll(connection, transaction)) results.Add(Map(row));
        return results;
    }

    public int Delete(int id, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null) => gateway.Delete(id, connection, transaction);

    private static MedicalProfessional Map(MedicalProfessionalRecord row) => new()
    {
        Id = checked((int)row.Id), FirstName = row.FirstName, LastName = row.LastName,
        Title = row.Title, Specialty = row.Specialty
    };
}
