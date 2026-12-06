# SOEN-342-Project
Zeidan Chabo: 40281196
Giuseppe Ippolito: 40315749
Sofia Sanchez: 40247014

# Appointment Tracking System

This console application supports patient registration and search, professional availability management, appointment booking, cancellationand rescheduling, CSV availability import/export, and iCalendar export.

## Run

Requires the .NET 10 SDK. From this directory, run:

```bash
dotnet run --project ATS.csproj
```

The app creates the SQLite database and tables on startup if they do not exist. It loads saved patients, professionals, availabilities, and appointments when it starts. New or imported data is saved to the database.

The database file is `Data/appointment_system.db` under the application's output directory. The schema is in `Persistence/schema.sql`.


## Accounts and roles

Doctor registration can link an existing Professional ID (from saved data) or create a new professional record with first name, last name, title, and specialty; that record's ID is stored on the doctor account. 

Patient registration asks whether they have a RAMQ number or a private insurance number, then requests only that number. A number matching an existing patient profile without an account links the new account to that profile. If that profile already has an account, registration is blocked. If the number has not been used, registration continues with a new patient profile. This is done because admin staff can register a patient but they don't create the patients account, so if the patient creates their account, it will be linked to their existing patient record. 

Doctors can view their linked professional record's upcoming availabilities, view and finalize their booked appointments, export that professional's calendar, and use **View patient files** to search for patients and review consultation notes for their completed appointments. 

Patients can search availability, book for themselves, view their booked appointments, export their own appointments to iCalendar, and view their linked patient information. Appointment listings identify appointment IDs, people, and date/time. 

Creating a new patient profile requires first name, last name, date of birth, and phone number. RAMQ and private insurance numbers are optional separate fields;. They are stored in `PatientDetails`, linked to the unique patient ID in `Patients`. A patient record can be linked to at most one login account, and RAMQ and private insurance numbers must each be unique. An unused number can be entered for a new profile; an existing number can only claim its matching profile if it has no account yet.

## Availability CSV format

The importer accepts availability CSV files with this exact header and column order:

```text
Professional ID,First Name,Last Name,Title,Specialty,Date,Start,End
```

Professional IDs must be positive integers. CSV dates use `yyyy-MM-dd`; start and end times use 24-hour `HH:mm`. Each row represents one availability slot. The importer skips malformed rows and reports the line numbers. It does not import appointment or waiting-list CSV files.

CSV export uses the same eight-column format.

## Persistence

The persistence layer uses `Microsoft.Data.Sqlite`, Table Data Gateways, and Data Mappers for patients, medical professionals, availabilities, and appointments. SQLite foreign keys are enabled for each connection. The database is created beside the built application, so separate build configurations can have separate database files.


## iCalendar export

iCalendar exports appointments selected by professional ID, patient ID, or referral type. By default, selection begins at the current clinic date; an optional start date is inclusive. Cancelled appointments are excluded. The generated event contains a generic title and start/end times, without patient names or referral text. The `.ics` file is a snapshot for manual import into a calendar application; this app does not synchronize with online calendars.

## Current scope

The console application has basic username/password login and role-specific menus for doctors, clinic staff, and patients. Patient and clinic staff accounts can reschedule booked appointments. Patients can join the waitlist when their booking request has no available slots. Clinic staff can view and reorder the queue or remove entries; cancellations do not automatically offer appointments. Patient arrival recording, referral management, and resource allocation are supported.

## Appointment finalization service

`AppointmentService.FinalizeAppointment` completes a booked appointment and saves
separate optional fields for observations, diagnoses, treatment recommendations,
follow-up requirements, and additional notes. Blank fields are stored as null.
Cancelled or completed appointments cannot be finalized, and completed appointments
cannot be cancelled. Consultation fields and notes are not included in
calendar exports.


## Referral management

Internal Medical Professionals can issue referrals for existing patients, and clinic staff can record referrals from external professionals. Internal referrals link the referring doctor’s Medical Professional ID, while external referrals store the referring doctor’s name. Each referral stores the referrer, requested specialty, clinical reason, priority, and status. Users can view a patient’s referrals and update their status. When booking an appointment, users can optionally link an existing referral belonging to that patient; one referral can be linked to multiple appointments.



## Resource allocation

Clinic staff can create resources at existing clinics, check availability over a time range, and view or change an appointment's resources through **Manage resources**. Types are `ExaminationRoom`, `Equipment`, and `HumanResource`; human resources represent generic capacity, such as a nurse assistant. Each record represents one reservable unit.

Booking automatically assigns one examination room and, for Cardiology, an `ECG machine`; Dermatology requires a `Dermatoscope`, Orthopedics an `Examination table`, and Pediatrics an `Infant scale`. Other specialties require only a room. Booking can use any free examination room at the appointment's clinic, regardless of its name or number. Human resources are added manually. Staff may remove any allocation, including automatically assigned resources, and add available resources at the same clinic.

A resource cannot be assigned to two appointments whose time slots overlap. Back-to-back bookings are allowed; cancellation releases resources. Booking saves the appointment and allocations together. Rescheduling allocates suitable resources for the replacement and cancels the original in one transaction. If any required or staff-added resource is unavailable, the original booking remains in place.


## Activity audit trail

Significant actions are saved immediately in SQLite with the acting user's ID, a short action description containing the relevant record ID, and a UTC timestamp. The log starts empty and records successful patient, professional, appointment, referral, availability, resource, waitlist, clinical record access, and CSV/iCalendar import or export actions. Entries do not contain passwords, insurance numbers, diagnoses, or clinical notes. The application has no menu for changing or deleting audit entries.
