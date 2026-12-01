using System;
using System.Collections.Generic;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;

// All production references to the external library are confined to this gateway.
public sealed class IcalNetExportGateway : ICalendarExportGateway
{
    public string Serialize(IReadOnlyCollection<CalendarExportEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        var calendar = new Ical.Net.Calendar
        {
            ProductId = "-//ATS//Appointment Export//EN",
            Version = "2.0"
        };
        foreach (var item in events)
        {
            if (string.IsNullOrWhiteSpace(item.Uid) || item.End <= item.Start)
                throw new ArgumentException("Calendar events require a UID and a positive duration.", nameof(events));
            calendar.Events.Add(new CalendarEvent
            {
                Uid = item.Uid,
                DtStamp = CalDateTime.UtcNow,
                Summary = item.Summary,
                DtStart = new CalDateTime(item.Start.UtcDateTime),
                DtEnd = new CalDateTime(item.End.UtcDateTime)
            });
        }
        return new CalendarSerializer().SerializeToString(calendar)
            ?? throw new InvalidOperationException("The calendar library did not produce export text.");
    }
}
