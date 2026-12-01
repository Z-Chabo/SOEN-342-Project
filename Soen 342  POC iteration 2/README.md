# Appointment booking proof of concept

This iteration supports booking an appointment for a patient at the clinic or
over the phone, and searching a professional's availability directly or during
booking.

- `Patient` identifies a registered patient.
- `PatientService` registers patients, assigns unique IDs, and finds patients by
  ID or a case-insensitive name search. Names may be shared by different patients.
- `Appointment` stores the registered patient, professional ID, start/end times,
  booking method, optional referral type, status, and stable opaque calendar UID.
- `BookingMethod` distinguishes `InClinic` and `ByPhone` bookings.
- `AppointmentService` searches available slots and reserves an available slot.
  Booking checks and reservation occur under one lock to prevent two callers
  from reserving the same professional and time in a service instance.

## Run

Requires the .NET 10 SDK. Run the demonstration with:

```powershell
dotnet run --project ATS.csproj
```

Run the workflow and calendar export checks with:

```powershell
dotnet run --project tests/ATS.Tests.csproj
```

## Iteration assumptions

Availability starts empty. `CreateAvailability` stores a slot for a positive
professional ID with a start and end time, rejecting invalid time ranges and
overlapping slots for the same professional. Adjacent slots are allowed.
Searching returns future, unbooked slot start times; booking reserves one whole
slot. `CreateRepeatingAvailability` repeats selected weekdays across an inclusive
date range, dividing each day's hours into equal slots. Daily times must be
within one day (end before midnight), and the positive slot duration must divide
the daily range exactly. Any overlap rejects the entire schedule. A range with
no matching weekdays creates no slots.

For example, Mondays in November with 30-minute slots from 09:00 to 12:00:

```csharp
service.CreateRepeatingAvailability(
    101, new DateTime(2026, 11, 1), new DateTime(2026, 11, 30),
    new[] { DayOfWeek.Monday }, TimeSpan.FromHours(9),
    TimeSpan.FromHours(12), TimeSpan.FromMinutes(30));
```

The application starts with no patients, professionals, availabilities, or appointments.
Use option 6 to register a patient once; the application assigns their ID.
Option 7 searches by name, or lists all registered patients with a blank search.
Booking lists/searches registered patients and asks for an existing patient ID,
reusing that record for subsequent appointments. Unregistered IDs are rejected
by the booking service, including when called outside the console.
Use option 3 to enter a professional and create an individual availability slot
or create a repeating schedule using a professional ID,
or option 4 to import a CSV with columns
`First Name,Last Name,Title,Specialty,Date,Start,End`.
CSV files are stored in `Data/` and copied beside the application when built.
At the import prompt, enter just the file name, such as `future_availability.csv`
or `professional_availability.csv`. Full paths are also accepted. To add another
CSV, place it in `Data/` before running the application.
No sample file is loaded automatically. Option 2 lists all future, unbooked slots
grouped by professional, including their IDs, dates, and start/end times.
Option 1 lists professionals with availability and lets you select a date to book
a slot. Repeating schedules created using only an ID appear as `Professional ID: ...`
when no name has been entered or imported for that ID.
If the schedule is empty, the application directs you to option 3 or 4.
Times use the clinic computer's local time. Option 5 exports availability to CSV.
Monthly recurrence is not implemented yet. Weekly recurrence is available through
option 3 and the service API.

Data is held in memory for one service instance and is lost when the application
exits. Both booking methods follow the same availability rules. This iteration
does not include a graphical user interface, database,
or authentication.

## iCalendar appointment export

After registering a patient and creating availability, use option 1 to book.
The end time is copied from the booked availability slot; it is not assumed to
be a fixed duration. Enter an optional referral type during booking. This is a
simple classification field, not a complete referral management implementation.

Option 8 exports booked appointments by exactly one of professional ID, patient
ID, or referral type (case-insensitive). Blank start date means the current
clinic date, including appointments earlier that day; an explicit start date is
inclusive. Cancelled appointments are excluded. If nothing matches, no file is
created. Enter a destination filename or full path; `.ics` is appended when
missing, and replacing an existing file requires confirmation. Option 9 cancels
an appointment using the appointment ID printed after booking and releases its slot.

The service projects appointments into `CalendarExportEvent` records containing
only an opaque UID, generic `Medical appointment` title, start, and end. No patient
names, internal patient/professional IDs, referral text, notes, diagnoses, insurance
details, or RAMQ fields are serialized. This applies to all export types,
including professional calendars. The current patient model has only ID and name;
future confidential fields must not be added to this export projection.

`AppointmentExportService` applies domain selection/privacy rules and depends on
`ICalendarExportGateway`. `IcalNetExportGateway` implements that interface and
is the only production class using Ical.Net (NuGet version 5.2.4). It serializes
RFC 5545 calendar text. `CalendarExportConsole` handles prompts and UTF-8 file
writing. The initial build restores the NuGet package and its dependencies.

Appointments use the clinic computer's local timezone, consistent with booking.
The service converts them to UTC for export, applying the offset for each date,
including daylight saving. Invalid or ambiguous DST-transition times are rejected
instead of guessing an instant. A configured timezone and clock may be supplied
to the export service for testing or deployment. Calendar UIDs remain stable for
the lifetime of each appointment; persist them along with appointments when adding
SQLite. Export is a snapshot for manual import, not an online synchronization or
cancellation-notification service.

Example: register a patient (6), create a future slot (3), book it (1), export by
patient ID (8), then import the resulting `.ics` into a calendar application.
The console is a staff-facing prototype; authentication/role enforcement and
SQLite persistence remain separate Iteration III work.

Updated UML and a sample professional export interaction are in
[the diagrams document]. It includes all presentation and
domain objects participating in that sample export.

Library documentation: https://github.com/ical-org/ical.net/wiki
