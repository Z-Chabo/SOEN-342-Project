# Appointment Tracking System

This console application supports patient registration and search, professional availability management, appointment booking and cancellation, CSV availability import/export, and iCalendar export.

## Run

Requires the .NET 10 SDK. From this directory, run:

```bash
dotnet run --project ATS.csproj
```

The app creates the SQLite database and tables on startup if they do not exist. It loads saved patients, professionals, availabilities, and appointments when it starts. New or imported data is saved to the database.

The database file is `Data/appointment_system.db` under the application's output directory. For a Debug run this is usually `bin/Debug/net10.0/Data/appointment_system.db`. The schema is in `Persistence/schema.sql`.

To inspect the database from this directory:

```bash
sqlite3 "bin/Debug/net10.0/Data/appointment_system.db"
```

Then use `.tables` or query a table, for example `SELECT * FROM Availabilities;`.

## Menu

- **1:** Book an appointment in an available slot for a registered patient.
- **2:** List future, unbooked availability by professional.
- **3:** Create an individual slot or a repeating weekly schedule.
- **4:** Import availability from a CSV file.
- **5:** Export availability to CSV.
- **6:** Register a patient.
- **7:** Search patients by name, or list all patients with a blank search.
- **8:** Export booked appointments to an iCalendar `.ics` file.
- **9:** Cancel an appointment; the cancelled record remains stored and its slot becomes available again.
- **10:** Finalize a booked appointment with optional additional notes and mark it completed.
- **0:** Exit.

Date prompts accept `yyyy-M-d` or `yyyy-MM-dd`, such as `2030-7-5`. Time prompts use 12-hour time with AM/PM, such as `5:30 PM`.

## Availability CSV format

The importer accepts availability CSV files with this exact header and column order:

```text
Professional ID,First Name,Last Name,Title,Specialty,Date,Start,End
```

Professional IDs must be positive integers. CSV dates use `yyyy-MM-dd`; start and end times use 24-hour `HH:mm`. Each row represents one availability slot. The importer skips malformed rows and reports the line numbers. It does not import appointment or waiting-list CSV files.

At the import prompt, enter a filename from `Data/` (for example, `future_availability.csv` or `professional_availability.csv`) or a full file path. The bundled files are:

- `future_availability.csv`: 25 upcoming slots from December 9 through December 16, 2026.
- `professional_availability.csv`: a larger future schedule from December 9, 2026 through January 6, 2027.
- `past_availability.csv`: historical sample data; imported past slots are stored but will not appear as bookable future availability.

The other CSV files in `Data/` contain sample booked-appointment and waiting-list information, but those formats are not imported by the current application.

CSV export uses the same eight-column format, including professional IDs. A professional without stored name details is exported with blank professional detail fields; the current importer requires every field to be non-empty, so those ID-only rows cannot be re-imported without adding professional details first. Repeating schedules by professional ID likewise require that professional to exist in the database.

## Persistence

The persistence layer uses `Microsoft.Data.Sqlite`, Table Data Gateways, and Data Mappers for patients, medical professionals, availabilities, and appointments. SQLite foreign keys are enabled for each connection. The database is created beside the built application, so separate build configurations can have separate database files.

The application persists appointment details, but does not persist the calendar event UID. A loaded appointment receives a newly generated UID, so exporting the same appointment after restarting may produce a different event UID.

## iCalendar export

Option 8 exports appointments selected by professional ID, patient ID, or referral type. By default, selection begins at the current clinic date; an optional start date is inclusive. Cancelled appointments are excluded. The generated event contains a generic title and start/end times, without patient names or referral text. The `.ics` file is a snapshot for manual import into a calendar application; this app does not synchronize with online calendars.

## Current scope

The current console application does not implement authentication or role checks, appointment rescheduling, patient arrival recording, waitlist workflows, full referral management, or resource allocation. The appointment's referral field is only a text classification. Payments, invoices, prescriptions, and electronic transfers to RAMQ or pharmacies are excluded from this iteration's assignment scope.

## Appointment finalization service

`AppointmentService.FinalizeAppointment(appointmentId, notes)` completes a booked
appointment and saves optional free-text notes. Blank notes are stored as null.
Cancelled or completed appointments cannot be finalized, and completed appointments
cannot be cancelled. If saving fails, the in-memory status and notes are restored.
Console option 10 asks for a doctor's name (partial, case-insensitive matches are
accepted), lets you choose if multiple doctors match, and lists that doctor's booked
appointments. Completed and cancelled appointments are excluded. Enter an appointment
ID and optional notes, leave the ID blank to list again, or enter 0 to return. Notes are excluded from calendar exports.
Startup automatically upgrades the original SQLite appointments table to support
completed status and notes, preserving existing appointment records.
