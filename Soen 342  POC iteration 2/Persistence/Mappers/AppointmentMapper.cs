using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

/// <summary>Maps appointment rows and resolves their Patient relationship.</summary>
public sealed class AppointmentMapper
{
    private readonly AppointmentGateway gateway;
    private readonly PatientMapper patientMapper;

    public AppointmentMapper(AppointmentGateway gateway, PatientMapper patientMapper)
    {
        this.gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
        this.patientMapper = patientMapper ?? throw new ArgumentNullException(nameof(patientMapper));
    }

    public Appointment Save(Appointment appointment, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(appointment);
        ArgumentNullException.ThrowIfNull(appointment.Patient);
        long id;
        if (appointment.Id == 0)
            id = gateway.Insert(appointment.Patient.Id, appointment.ProfessionalId,
                appointment.DateTime, appointment.End, appointment.ReferralType, appointment.ReferralId,
                (int)appointment.Status, appointment.Arrived, appointment.ArrivalTime,
                appointment.ClinicLocationId,
                connection, transaction, appointment.AdditionalNotes,
                appointment.Observations, appointment.Diagnosis, appointment.TreatmentRecommendations,
                appointment.FollowUpRequirements);
        else
        {
            if (gateway.Update(appointment.Id, appointment.Patient.Id, appointment.ProfessionalId,
                    appointment.DateTime, appointment.End, appointment.ReferralType, appointment.ReferralId,
                    (int)appointment.Status, appointment.Arrived, appointment.ArrivalTime,
                    appointment.ClinicLocationId,
                    connection, transaction, appointment.AdditionalNotes,
                    appointment.Observations, appointment.Diagnosis, appointment.TreatmentRecommendations,
                    appointment.FollowUpRequirements) == 0)
                throw new InvalidOperationException($"Appointment {appointment.Id} was not found.");
            id = appointment.Id;
        }

        return new Appointment
        {
            Id = checked((int)id), Patient = appointment.Patient,
            ProfessionalId = appointment.ProfessionalId, DateTime = appointment.DateTime,
            End = appointment.End, ReferralType = appointment.ReferralType, ReferralId = appointment.ReferralId,
            Status = appointment.Status,
            Arrived = appointment.Arrived, ArrivalTime = appointment.ArrivalTime,
            ClinicLocationId = appointment.ClinicLocationId,
            AdditionalNotes = appointment.AdditionalNotes, CalendarUid = appointment.CalendarUid,
            Observations = appointment.Observations, Diagnosis = appointment.Diagnosis,
            TreatmentRecommendations = appointment.TreatmentRecommendations,
            FollowUpRequirements = appointment.FollowUpRequirements
        };
    }

    public Appointment? FindById(int id, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null)
    {
        AppointmentRecord? row = gateway.SelectById(id, connection, transaction);
        return row is null ? null : Map(row, connection, transaction);
    }

    public IReadOnlyList<Appointment> FindByPatient(int patientId,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        MapMany(gateway.SelectByPatient(patientId, connection, transaction), connection, transaction);

    public IReadOnlyList<Appointment> FindByProfessional(int professionalId,
        SqliteConnection? connection = null, SqliteTransaction? transaction = null) =>
        MapMany(gateway.SelectByProfessional(professionalId, connection, transaction), connection, transaction);

    public IReadOnlyList<Appointment> FindAll(SqliteConnection? connection = null,
        SqliteTransaction? transaction = null) =>
        MapMany(gateway.SelectAll(connection, transaction), connection, transaction);

    public int Delete(int id, SqliteConnection? connection = null,
        SqliteTransaction? transaction = null) => gateway.Delete(id, connection, transaction);

    private IReadOnlyList<Appointment> MapMany(IEnumerable<AppointmentRecord> rows,
        SqliteConnection? connection, SqliteTransaction? transaction)
    {
        var results = new List<Appointment>();
        foreach (AppointmentRecord row in rows) results.Add(Map(row, connection, transaction));
        return results;
    }

    private Appointment Map(AppointmentRecord row, SqliteConnection? connection,
        SqliteTransaction? transaction)
    {
        Patient patient = patientMapper.FindById(checked((int)row.PatientId), connection, transaction)
            ?? throw new InvalidOperationException($"Patient {row.PatientId} referenced by appointment {row.Id} was not found.");
        return new Appointment
        {
            Id = checked((int)row.Id), Patient = patient,
            ProfessionalId = checked((int)row.ProfessionalId), DateTime = row.Start,
            End = row.End, ReferralType = row.ReferralType, ReferralId = row.ReferralId is long rid ? checked((int)rid) : null,
            Status = (AppointmentStatus)row.Status,
            Arrived = row.Arrived, ArrivalTime = row.ArrivalTime,
            ClinicLocationId = checked((int)row.ClinicLocationId),
            AdditionalNotes = row.AdditionalNotes, Observations = row.Observations,
            Diagnosis = row.Diagnosis, TreatmentRecommendations = row.TreatmentRecommendations,
            FollowUpRequirements = row.FollowUpRequirements
        };
    }
}
