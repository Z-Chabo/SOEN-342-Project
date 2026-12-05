using System;
using System.Collections.Generic;
using System.Linq;

public sealed class AppointmentExportService
{
    private readonly ScheduleState state;
    private readonly ICalendarExportGateway gateway;
    private readonly Func<DateTime> now;
    private readonly TimeZoneInfo clinicTimeZone;
    private readonly ReferralService? referrals;

    public AppointmentExportService(AvailabilityService availabilityService,
        ICalendarExportGateway gateway, Func<DateTime>? now = null,
        TimeZoneInfo? clinicTimeZone = null, ReferralService? referrals = null)
    {
        ArgumentNullException.ThrowIfNull(availabilityService);
        ArgumentNullException.ThrowIfNull(gateway);
        state = availabilityService.State;
        this.gateway = gateway;
        this.now = now ?? (() => DateTime.Now);
        this.clinicTimeZone = clinicTimeZone ?? TimeZoneInfo.Local;
        this.referrals = referrals;
    }

    public CalendarExportResult Export(AppointmentExportFilter filter, DateTime? startDate = null)
    {
        ArgumentNullException.ThrowIfNull(filter);
        Dictionary<int, string?> referralSpecialties = GetCurrentReferralSpecialties();
        Func<Appointment, bool> matches = filter switch
        {
            AppointmentExportFilter.Professional p when p.Id > 0 => a => a.ProfessionalId == p.Id,
            AppointmentExportFilter.Patient p when p.Id > 0 => a => a.Patient.Id == p.Id,
            AppointmentExportFilter.Referral r when !string.IsNullOrWhiteSpace(r.Type) =>
                a => a.ReferralId is int id && referralSpecialties.TryGetValue(id, out string? specialty) &&
                    string.Equals(specialty, r.Type.Trim(), StringComparison.OrdinalIgnoreCase),
            _ => throw new ArgumentException("Select a positive professional/patient ID or a referral type.", nameof(filter))
        };
        var firstDate = (startDate ?? now()).Date;
        List<CalendarExportEvent> events;
        lock (state.Sync)
        {
            events = state.Appointments
                .Where(a => a.Status == AppointmentStatus.Booked && a.DateTime >= firstDate)
                .Where(matches)
                .OrderBy(a => a.DateTime).ThenBy(a => a.Id)
                .Select(a => new CalendarExportEvent(a.CalendarUid, "Medical appointment",
                    ToOffset(a.DateTime), ToOffset(a.End)))
                .ToList();
        }
        // Serialize the snapshot outside the state lock. Patient identities and
        // referral text are deliberately absent from the gateway's input.
        return new CalendarExportResult(gateway.Serialize(events), events.Count);
    }

    public string[] GetReferralSpecialties() => GetCurrentReferralSpecialties().Values
        .Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value!)
        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(value => value).ToArray();

    private Dictionary<int, string?> GetCurrentReferralSpecialties()
    {
        var specialties = new Dictionary<int, string?>();
        if (referrals is null) return specialties;
        lock (state.Sync)
            foreach (var patient in state.Patients)
                foreach (var referral in referrals.GetForPatient(patient.Id))
                    specialties[referral.Id] = referral.RequestedSpecialty;
        return specialties;
    }

    private DateTimeOffset ToOffset(DateTime value)
    {
        var local = DateTime.SpecifyKind(value, DateTimeKind.Unspecified);
        if (clinicTimeZone.IsInvalidTime(local) || clinicTimeZone.IsAmbiguousTime(local))
            throw new ArgumentException("An appointment time is ambiguous or invalid at a daylight-saving transition.");
        return new DateTimeOffset(local, clinicTimeZone.GetUtcOffset(local));
    }
}
