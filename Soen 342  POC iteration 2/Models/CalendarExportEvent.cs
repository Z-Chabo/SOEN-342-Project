using System;

// Only explicitly permitted calendar fields cross the library boundary.
public sealed record CalendarExportEvent(
    string Uid, string Summary, DateTimeOffset Start, DateTimeOffset End);
