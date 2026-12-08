using System;
using System.Linq;

public class AppointmentService
{
    private readonly AvailabilityService availabilityService;
    private readonly ScheduleState state;
    private readonly AppointmentMapper? mapper;
    private readonly ReferralService? referrals;
    private readonly ResourceService? resources;

    public AppointmentService(AvailabilityService availabilityService, AppointmentMapper? mapper = null,
        ReferralService? referrals = null, ResourceService? resources = null)
    {
        ArgumentNullException.ThrowIfNull(availabilityService);
        this.availabilityService = availabilityService;
        state = availabilityService.State;
        this.mapper = mapper;
        this.referrals = referrals;
        this.resources = resources;
        if (mapper is not null) state.Appointments.AddRange(mapper.FindAll());
    }

    // Use case 2: Book an Appointment
    public Appointment BookAppointment(
        Patient patient,
        int professionalId,
        DateTime requestedTime,
        int? referralId = null) => BookAppointmentCore(patient, professionalId, requestedTime, referralId);

    private Appointment BookAppointmentCore(Patient patient, int professionalId, DateTime requestedTime,
        int? referralId, Appointment? original = null)
    {
        ArgumentNullException.ThrowIfNull(patient);
        if (patient.Id <= 0 || string.IsNullOrWhiteSpace(patient.Name))
            throw new ArgumentException("A patient must have a positive ID and a name.", nameof(patient));
        if (professionalId <= 0)
            throw new ArgumentOutOfRangeException(nameof(professionalId));

        // Check availability and reserve the slot as one operation.
        lock (state.Sync)
        {
            // Resolve the registry record, so callers cannot book an unregistered
            // patient or replace a registered patient's details through booking.
            patient = state.Patients.Find(p => p.Id == patient.Id)
                ?? throw new ArgumentException("Patient is not registered.", nameof(patient));

            if (referralId is int selectedReferral)
            {
                Referral? linkedReferral = referrals?.FindById(selectedReferral);
                if (linkedReferral is null || linkedReferral.PatientId != patient.Id)
                    throw new ArgumentException("The referral does not belong to this patient.", nameof(referralId));
                if (string.Equals(linkedReferral.Status, "Completed", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(
                        "A completed referral cannot be used to book or reschedule an appointment.");

                var professional = availabilityService.FindProfessionalById(professionalId)
                    ?? throw new ArgumentException("The selected professional was not found.", nameof(professionalId));
                if (linkedReferral.RequestedProfessionalId is int targetId && professionalId != targetId)
                    throw new InvalidOperationException(
                        $"This referral requests professional ID {targetId}. Choose the requested professional.");
                if (!string.Equals(linkedReferral.RequestedSpecialty.Trim(), professional.Specialty.Trim(),
                    StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(
                        $"This referral requests {linkedReferral.RequestedSpecialty}, but the selected professional's specialty is {professional.Specialty}. Choose a matching professional.");
            }

            // Indirectly use Search Availability.
            var available = availabilityService.SearchAvailability(
                professionalId, requestedTime.Date);

            if (!available.Contains(requestedTime) && !(original is not null &&
                original.ProfessionalId == professionalId && original.Start == requestedTime && requestedTime > DateTime.Now))
            {
                throw new InvalidOperationException(
                    "The requested appointment is unavailable.");
            }

            Availability selectedSlot = state.Availabilities.Single(a =>
                a.ProfessionalId == professionalId && a.Start == requestedTime);
            if (state.Appointments.Any(a => a.Status == AppointmentStatus.Booked &&
                a.Id != original?.Id && a.Patient.Id == patient.Id &&
                requestedTime < a.End && selectedSlot.End > a.Start))
                throw new InvalidOperationException(
                    "This patient already has an appointment at this time. Choose another time.");

            Appointment appointment = new Appointment
            {
                Id = mapper is null ? state.Appointments.Count + 1 : 0,
                Patient = patient,
                ProfessionalId = professionalId,
                Start = requestedTime,
                End = selectedSlot.End,
                ClinicLocationId = selectedSlot.ClinicLocationId,
                ReferralId = referralId
            };

            if (mapper is not null) appointment = resources is null ? mapper.Save(appointment) : resources.SaveBooking(appointment, mapper, original);

            state.Appointments.Add(appointment);
            if (original is null) AuditService.Record("Booked appointment", appointment.Id);
            return appointment;
        }
    }

    public Appointment FindById(int appointmentId)
    {
        lock (state.Sync)
            return state.Appointments.Find(a => a.Id == appointmentId)
                ?? throw new ArgumentException("Appointment was not found.");
    }

    public Appointment[] GetAppointmentsForProfessional(int professionalId)
    {
        if (professionalId <= 0) throw new ArgumentOutOfRangeException(nameof(professionalId));
        lock (state.Sync)
            return state.Appointments.Where(a => a.ProfessionalId == professionalId)
                .OrderBy(a => a.Start).ThenBy(a => a.Id).ToArray();
    }

    public Appointment[] GetAppointmentsForPatient(int patientId)
    {
        if (patientId <= 0) throw new ArgumentOutOfRangeException(nameof(patientId));
        lock (state.Sync)
            return state.Appointments.Where(a => a.Patient.Id == patientId)
                .OrderBy(a => a.Start).ThenBy(a => a.Id).ToArray();
    }

    public Appointment[] GetAppointmentsForDate(DateTime date)
    {
        lock (state.Sync)
            return state.Appointments.Where(a => a.Status == AppointmentStatus.Booked && a.Start.Date == date.Date)
                .OrderBy(a => a.Start).ThenBy(a => a.Id).ToArray();
    }

    public Appointment RegisterArrival(int appointmentId, DateTime? arrivalTime = null)
    {
        if (appointmentId <= 0) throw new ArgumentOutOfRangeException(nameof(appointmentId));
        lock (state.Sync)
        {
            var appointment = state.Appointments.Find(a => a.Id == appointmentId)
                ?? throw new ArgumentException("Appointment was not found.", nameof(appointmentId));
            if (appointment.Status != AppointmentStatus.Booked)
                throw new InvalidOperationException("Only booked appointments can be marked as arrived.");
            if (appointment.Arrived)
                throw new InvalidOperationException("Arrival has already been recorded for this appointment.");

            appointment.Arrived = true;
            DateTime recordedAt = arrivalTime ?? DateTime.Now;
            appointment.ArrivalTime = new DateTime(recordedAt.Year, recordedAt.Month,
                recordedAt.Day, recordedAt.Hour, recordedAt.Minute, 0, recordedAt.Kind);
            try
            {
                if (mapper is not null) mapper.Save(appointment);
            }
            catch
            {
                appointment.Arrived = false;
                appointment.ArrivalTime = null;
                throw;
            }
            return appointment;
        }
    }

    public Appointment RescheduleAppointment(int appointmentId, int professionalId, DateTime requestedTime)
    {
        if (appointmentId <= 0) throw new ArgumentOutOfRangeException(nameof(appointmentId));
        if (professionalId <= 0) throw new ArgumentOutOfRangeException(nameof(professionalId));
        lock (state.Sync)
        {
            var current = state.Appointments.Find(a => a.Id == appointmentId)
                ?? throw new ArgumentException("Appointment was not found.", nameof(appointmentId));
            if (current.Status != AppointmentStatus.Booked)
                throw new InvalidOperationException("Only booked appointments can be rescheduled.");
            if (current.Arrived)
                throw new InvalidOperationException("An appointment with a recorded arrival cannot be rescheduled.");

            if (resources is not null && mapper is not null)
            {
                var saved = BookAppointmentCore(current.Patient, professionalId, requestedTime, current.ReferralId, current);
                current.Status = AppointmentStatus.Cancelled;
                AuditService.Record("Rescheduled appointment", saved.Id);
                return saved;
            }
            Appointment replacement = BookAppointmentCore(current.Patient, professionalId, requestedTime, current.ReferralId, current);
            current.Status = AppointmentStatus.Cancelled;
            try { if (mapper is not null) mapper.Save(current); }
            catch
            {
                current.Status = AppointmentStatus.Booked;
                replacement.Status = AppointmentStatus.Cancelled;
                if (mapper is not null) mapper.Save(replacement);
                throw;
            }
            AuditService.Record("Rescheduled appointment", replacement.Id);
            return replacement;
        }
    }

    public void FinalizeAppointment(int appointmentId, string? notes = null) =>
        FinalizeAppointment(appointmentId, null, null, null, null, notes);

    public void FinalizeAppointment(int appointmentId, string? observations,
        string? diagnosis, string? treatmentRecommendations,
        string? followUpRequirements, string? additionalNotes)
    {
        if (appointmentId <= 0) throw new ArgumentOutOfRangeException(nameof(appointmentId));
        lock (state.Sync)
        {
            var appointment = state.Appointments.Find(a => a.Id == appointmentId)
                ?? throw new ArgumentException("Appointment was not found.", nameof(appointmentId));
            if (appointment.Status != AppointmentStatus.Booked)
                throw new InvalidOperationException("Only booked appointments can be finalized.");

            var previous = (appointment.Observations, appointment.Diagnosis,
                appointment.TreatmentRecommendations, appointment.FollowUpRequirements,
                appointment.AdditionalNotes);
            appointment.Observations = Clean(observations);
            appointment.Diagnosis = Clean(diagnosis);
            appointment.TreatmentRecommendations = Clean(treatmentRecommendations);
            appointment.FollowUpRequirements = Clean(followUpRequirements);
            appointment.AdditionalNotes = Clean(additionalNotes);
            appointment.Status = AppointmentStatus.Completed;
            try
            {
                if (mapper is not null) mapper.Save(appointment);
                AuditService.Record("Finalized appointment", appointment.Id);
            }
            catch
            {
                (appointment.Observations, appointment.Diagnosis,
                    appointment.TreatmentRecommendations, appointment.FollowUpRequirements,
                    appointment.AdditionalNotes) = previous;
                appointment.Status = AppointmentStatus.Booked;
                throw;
            }
        }
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public void CancelAppointment(int appointmentId)
    {
        if (appointmentId <= 0) throw new ArgumentOutOfRangeException(nameof(appointmentId));
        lock (state.Sync)
        {
            var appointment = state.Appointments.Find(a => a.Id == appointmentId)
                ?? throw new ArgumentException("Appointment was not found.", nameof(appointmentId));
            if (appointment.Status == AppointmentStatus.Completed)
                throw new InvalidOperationException("Completed appointments cannot be cancelled.");
            var previousStatus = appointment.Status;
            appointment.Status = AppointmentStatus.Cancelled;
            try { if (mapper is not null) mapper.Save(appointment); AuditService.Record("Cancelled appointment", appointment.Id); }
            catch { appointment.Status = previousStatus; throw; }
        }
    }
}
