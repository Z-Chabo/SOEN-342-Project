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
- **3:** Cancel an appointment; the cancelled record remains stored and its slot becomes available again.
- **4:** Reschedule a booked appointment by selecting a patient, their appointment, and a replacement professional/date/time.
- **5:** Create an individual slot or a repeating weekly schedule.
- **6:** Import availability from a CSV file.
- **7:** Export availability to CSV.
- **8:** Register a patient.
- **9:** Search patients by name, or list all patients with a blank search.
- **10:** Export booked appointments to an iCalendar `.ics` file.
- **11:** List user accounts.
- **12:** View the waitlist in queue order.
- **13:** Move a waitlist entry to a new queue position.
- **14:** Remove a waitlist entry; remaining positions are renumbered.
- **0:** Log out and return to the login/register screen.

## Accounts and roles

The current local SQLite database contains these starter accounts:

| Full name | Username | Password | Role | User ID | Professional ID |
| --- | --- | --- | --- | --- | --- |
| Amélie Tremblay | `amelie.tremblay` | `12345` | Doctor | 1 | 1 |
| Morgan Lee | `morgan.lee` | `12345` | Clinic staff | 2 | — |
| Émilie Lavoie | `emilie.lavoie` | `12345` | Patient | 3 | — |

Choose **Log in** or **Register** at startup. Registration asks for the role first, then role-specific information, a unique username, and a password. Doctor registration can link an existing Professional ID or create a new professional record with first name, last name, title, and specialty; that record's ID is stored on the doctor account. Patient registration asks whether they have a RAMQ number or a private insurance number, then requests only that number. A number matching an existing patient profile without an account links the new account to that profile. If that profile already has an account, registration is blocked. If the number has not been used, registration continues with a new patient profile. Passwords are stored as salted PBKDF2 hashes. These starter accounts are in the current local database; the application does not create them automatically. Clinic staff can list database accounts with their IDs, full names, and roles. Doctors can view their linked professional record's upcoming availabilities, view and finalize their booked appointments, export that professional's calendar, and use **View patient files** to search for patients and review consultation notes for their completed appointments. Patients can search availability, book for themselves, view their booked appointments, export their own appointments to iCalendar, and view their linked patient information. Appointment listings identify appointment IDs, people, date/time, and booking method. Logging out returns to the login/register screen without closing the application.

Creating a new patient profile requires first name, last name, date of birth, and phone number. RAMQ and private insurance numbers are optional separate fields; neither requires a provider or policy detail. They are stored in `PatientDetails`, linked to the unique patient ID in `Patients`. Existing patient rows are preserved by the schema update, including migration of older private policy values into the single private insurance number field. The current local database has fictional demonstration details for existing patient records; values prefixed with `DEMO` are not real insurance information. A patient record can be linked to at most one login account, and RAMQ and private insurance numbers must each be unique. An unused number can be entered for a new profile; an existing number can only claim its matching profile if it has no account yet.

To demonstrate claiming an unlinked sample patient record, register as a patient and use RAMQ `DEMO-RAMQ-0001` or `DEMO-RAMQ-0004`. These values refer to fictional sample data only.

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

Option 10 exports appointments selected by professional ID, patient ID, or referral type. By default, selection begins at the current clinic date; an optional start date is inclusive. Cancelled appointments are excluded. The generated event contains a generic title and start/end times, without patient names or referral text. The `.ics` file is a snapshot for manual import into a calendar application; this app does not synchronize with online calendars.

## Current scope

The console application now has basic username/password login and role-specific menus for doctors, clinic staff, and patients. Patient and clinic staff accounts can reschedule booked appointments. Patients can join the waitlist when their booking request has no available slots. Clinic staff can view and reorder the queue or remove entries; cancellations do not automatically offer appointments. Patient arrival recording, full referral management, and resource allocation are not implemented. The appointment's referral field is only a text classification. Payments, invoices, prescriptions, and electronic transfers to RAMQ or pharmacies are excluded from this iteration's assignment scope.

## Appointment finalization service

`AppointmentService.FinalizeAppointment` completes a booked appointment and saves
separate optional fields for observations, diagnoses, treatment recommendations,
follow-up requirements, and additional notes. Blank fields are stored as null.
Cancelled or completed appointments cannot be finalized, and completed appointments
cannot be cancelled. If saving fails, the in-memory status and consultation fields are
restored. Doctor finalization lists that doctor's booked appointments; completed and
cancelled appointments are excluded. Consultation fields and notes are not included in
calendar exports. Startup automatically upgrades existing SQLite appointment tables
with the consultation columns while preserving existing appointment data.
