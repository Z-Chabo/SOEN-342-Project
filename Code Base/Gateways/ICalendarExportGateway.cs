using System.Collections.Generic;

public interface ICalendarExportGateway
{
    string Serialize(IReadOnlyCollection<CalendarExportEvent> events);
}
