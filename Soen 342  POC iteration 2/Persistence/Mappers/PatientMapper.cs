using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

/// <summary>Maps Patient domain objects to and from Patients table records.</summary>
public sealed class PatientMapper
{
    private readonly PatientGateway gateway;

    public PatientMapper(PatientGateway gateway) => this.gateway = gateway ??
        throw new ArgumentNullException(nameof(gateway));

    public Patient Save(Patient patient, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(patient);
        long id = patient.Id == 0
            ? gateway.Insert(patient.Name, connection, transaction)
            : UpdateExisting(patient, connection, transaction);
        return new Patient { Id = checked((int)id), Name = patient.Name };
    }

    public Patient? FindById(int id, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null)
    {
        PatientRecord? row = gateway.SelectById(id, connection, transaction);
        return row is null ? null : Map(row);
    }

    public IReadOnlyList<Patient> FindAll(SqliteConnection? connection = null,
        SqliteTransaction? transaction = null)
    {
        var results = new List<Patient>();
        foreach (PatientRecord row in gateway.SelectAll(connection, transaction)) results.Add(Map(row));
        return results;
    }

    public int Delete(int id, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null) => gateway.Delete(id, connection, transaction);

    private long UpdateExisting(Patient patient, SqliteConnection? connection,
        SqliteTransaction? transaction)
    {
        if (gateway.Update(patient.Id, patient.Name, connection, transaction) == 0)
            throw new InvalidOperationException($"Patient {patient.Id} was not found.");
        return patient.Id;
    }

    private static Patient Map(PatientRecord row) =>
        new() { Id = checked((int)row.Id), Name = row.Name };
}
