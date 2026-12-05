PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS Patients (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Name TEXT NOT NULL CHECK (length(trim(Name)) > 0)
);

CREATE TABLE IF NOT EXISTS PatientDetails (
    PatientId INTEGER PRIMARY KEY,
    FirstName TEXT NOT NULL CHECK (length(trim(FirstName)) > 0),
    LastName TEXT NOT NULL CHECK (length(trim(LastName)) > 0),
    DateOfBirth TEXT NOT NULL,
    PhoneNumber TEXT NOT NULL CHECK (length(trim(PhoneNumber)) > 0),
    RamqNumber TEXT NULL,
    InsuranceNumber TEXT NULL,
    FOREIGN KEY (PatientId) REFERENCES Patients(Id) ON DELETE CASCADE
);


CREATE TABLE IF NOT EXISTS Users (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    FullName TEXT NOT NULL CHECK (length(trim(FullName)) > 0),
    Username TEXT NOT NULL COLLATE NOCASE UNIQUE CHECK (length(trim(Username)) > 0),
    PasswordHash TEXT NOT NULL,
    PasswordSalt TEXT NOT NULL,
    Role TEXT NOT NULL CHECK (Role IN ('Doctor', 'ClinicStaff', 'Patient')),
    PatientId INTEGER NULL,
    ProfessionalId INTEGER NULL,
    FOREIGN KEY (PatientId) REFERENCES Patients(Id),
    FOREIGN KEY (ProfessionalId) REFERENCES MedicalProfessionals(Id)
);

CREATE INDEX IF NOT EXISTS IX_Users_Username ON Users (Username);
CREATE UNIQUE INDEX IF NOT EXISTS UX_Users_PatientId
    ON Users (PatientId) WHERE PatientId IS NOT NULL;

CREATE TABLE IF NOT EXISTS MedicalProfessionals (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    FirstName TEXT NOT NULL CHECK (length(trim(FirstName)) > 0),
    LastName TEXT NOT NULL CHECK (length(trim(LastName)) > 0),
    Title TEXT NOT NULL CHECK (length(trim(Title)) > 0),
    Specialty TEXT NOT NULL CHECK (length(trim(Specialty)) > 0)
);

CREATE TABLE IF NOT EXISTS ClinicLocations (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Name TEXT NOT NULL COLLATE NOCASE UNIQUE CHECK (length(trim(Name)) > 0)
);

CREATE TABLE IF NOT EXISTS Referrals (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    PatientId INTEGER NOT NULL,
    ReferringProfessionalId INTEGER NULL,
    ReferringProfessionalName TEXT NOT NULL CHECK (length(trim(ReferringProfessionalName)) > 0),
    RequestedSpecialty TEXT NULL,
    RequestedProfessionalName TEXT NULL,
    ClinicalReason TEXT NOT NULL CHECK (length(trim(ClinicalReason)) > 0),
    Priority TEXT NOT NULL CHECK (length(trim(Priority)) > 0),
    Status TEXT NOT NULL DEFAULT 'Pending' CHECK (length(trim(Status)) > 0),
    FOREIGN KEY (PatientId) REFERENCES Patients(Id) ON DELETE CASCADE,
    FOREIGN KEY (ReferringProfessionalId) REFERENCES MedicalProfessionals(Id),
    CHECK (RequestedSpecialty IS NOT NULL OR RequestedProfessionalName IS NOT NULL)
);

CREATE INDEX IF NOT EXISTS IX_Referrals_Patient ON Referrals (PatientId, Id);

CREATE TABLE IF NOT EXISTS ProfessionalClinicLocation (
    ProfessionalId INTEGER NOT NULL,
    ClinicLocationId INTEGER NOT NULL,
    PRIMARY KEY (ProfessionalId, ClinicLocationId),
    FOREIGN KEY (ProfessionalId) REFERENCES MedicalProfessionals(Id) ON DELETE CASCADE,
    FOREIGN KEY (ClinicLocationId) REFERENCES ClinicLocations(Id) ON DELETE CASCADE
);

CREATE TABLE IF NOT EXISTS Availabilities (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ProfessionalId INTEGER NOT NULL,
    Start TEXT NOT NULL,
    End TEXT NOT NULL,
    ClinicLocationId INTEGER NOT NULL,
    FOREIGN KEY (ProfessionalId) REFERENCES MedicalProfessionals(Id),
    FOREIGN KEY (ClinicLocationId) REFERENCES ClinicLocations(Id),
    CHECK (julianday(End) > julianday(Start)),
    UNIQUE (ProfessionalId, Start)
);

CREATE INDEX IF NOT EXISTS IX_Availabilities_ProfessionalStart
    ON Availabilities (ProfessionalId, Start);

CREATE TABLE IF NOT EXISTS Appointments (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    PatientId INTEGER NOT NULL,
    ProfessionalId INTEGER NOT NULL,
    Start TEXT NOT NULL,
    End TEXT NOT NULL,
    ClinicLocationId INTEGER NOT NULL,
    ReferralType TEXT NULL,
    ReferralId INTEGER NULL,
    Status INTEGER NOT NULL DEFAULT 0 CHECK (Status IN (0, 1, 2)),
    Arrived INTEGER NOT NULL DEFAULT 0 CHECK (Arrived IN (0, 1)),
    ArrivalTime TEXT NULL,
    AdditionalNotes TEXT NULL,
    Observations TEXT NULL,
    Diagnosis TEXT NULL,
    TreatmentRecommendations TEXT NULL,
    FollowUpRequirements TEXT NULL,
    FOREIGN KEY (PatientId) REFERENCES Patients(Id),
    FOREIGN KEY (ProfessionalId) REFERENCES MedicalProfessionals(Id),
    FOREIGN KEY (ClinicLocationId) REFERENCES ClinicLocations(Id),
    FOREIGN KEY (ReferralId) REFERENCES Referrals(Id),
    CHECK (julianday(End) > julianday(Start))
);

CREATE INDEX IF NOT EXISTS IX_Appointments_PatientStart
    ON Appointments (PatientId, Start);

CREATE INDEX IF NOT EXISTS IX_Appointments_ProfessionalStart
    ON Appointments (ProfessionalId, Start);

CREATE UNIQUE INDEX IF NOT EXISTS UX_Appointments_ActiveProfessionalStart
    ON Appointments (ProfessionalId, Start)
    WHERE Status = 0;

CREATE TRIGGER IF NOT EXISTS TR_Appointments_NoOverlap_Insert
BEFORE INSERT ON Appointments
WHEN NEW.Status = 0
BEGIN
    SELECT CASE WHEN EXISTS (
        SELECT 1
        FROM Appointments existing
        WHERE existing.Status = 0
          AND julianday(NEW.Start) < julianday(existing.End)
          AND julianday(NEW.End) > julianday(existing.Start)
          AND (existing.ProfessionalId = NEW.ProfessionalId
               OR existing.PatientId = NEW.PatientId)
    ) THEN RAISE(ABORT, 'Booked appointments cannot overlap for the same professional or patient.') END;
END;

CREATE TRIGGER IF NOT EXISTS TR_Appointments_NoOverlap_Update
BEFORE UPDATE OF PatientId, ProfessionalId, Start, End, Status ON Appointments
WHEN NEW.Status = 0
BEGIN
    SELECT CASE WHEN EXISTS (
        SELECT 1
        FROM Appointments existing
        WHERE existing.Id <> NEW.Id
          AND existing.Status = 0
          AND julianday(NEW.Start) < julianday(existing.End)
          AND julianday(NEW.End) > julianday(existing.Start)
          AND (existing.ProfessionalId = NEW.ProfessionalId
               OR existing.PatientId = NEW.PatientId)
    ) THEN RAISE(ABORT, 'Booked appointments cannot overlap for the same professional or patient.') END;
END;

CREATE TABLE IF NOT EXISTS WaitlistEntries (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    PatientId INTEGER NOT NULL,
    RequestType TEXT NOT NULL CHECK (RequestType IN ('Professional', 'Specialty', 'DateRange')),
    ProfessionalId INTEGER NULL,
    Specialty TEXT NULL,
    StartDate TEXT NULL,
    EndDate TEXT NULL,
    QueuePosition INTEGER NOT NULL CHECK (QueuePosition > 0),
    FOREIGN KEY (PatientId) REFERENCES Patients(Id) ON DELETE CASCADE,
    FOREIGN KEY (ProfessionalId) REFERENCES MedicalProfessionals(Id),
    CHECK ((RequestType = 'Professional' AND ProfessionalId IS NOT NULL AND Specialty IS NULL AND StartDate IS NULL AND EndDate IS NULL)
        OR (RequestType = 'Specialty' AND ProfessionalId IS NULL AND Specialty IS NOT NULL AND StartDate IS NULL AND EndDate IS NULL)
        OR (RequestType = 'DateRange' AND ProfessionalId IS NULL AND Specialty IS NULL AND StartDate IS NOT NULL AND EndDate IS NOT NULL AND julianday(EndDate) >= julianday(StartDate)))
);

CREATE INDEX IF NOT EXISTS IX_WaitlistEntries_QueuePosition
    ON WaitlistEntries (QueuePosition, Id);

CREATE TABLE IF NOT EXISTS Resources (
    ResourceId INTEGER PRIMARY KEY AUTOINCREMENT,
    Name TEXT NOT NULL CHECK(length(trim(Name)) > 0),
    Type TEXT NOT NULL CHECK(Type IN ('ExaminationRoom', 'Equipment', 'HumanResource')),
    ClinicLocationId INTEGER NOT NULL REFERENCES ClinicLocations(Id)
);
CREATE TABLE IF NOT EXISTS AppointmentResource (
    AppointmentId INTEGER NOT NULL REFERENCES Appointments(Id) ON DELETE CASCADE,
    ResourceId INTEGER NOT NULL REFERENCES Resources(ResourceId),
    IsAutomatic INTEGER NOT NULL DEFAULT 0 CHECK (IsAutomatic IN (0, 1)),
    PRIMARY KEY (AppointmentId, ResourceId)
);
CREATE INDEX IF NOT EXISTS IX_AppointmentResource_Resource ON AppointmentResource(ResourceId);
CREATE TRIGGER IF NOT EXISTS TR_AppointmentResource_Validate
BEFORE INSERT ON AppointmentResource
BEGIN
    SELECT CASE WHEN NOT EXISTS (
        SELECT 1 FROM Resources r JOIN Appointments a ON a.Id = NEW.AppointmentId
        WHERE r.ResourceId = NEW.ResourceId AND r.ClinicLocationId = a.ClinicLocationId
    ) THEN RAISE(ABORT, 'Resource must belong to the appointment clinic.') END;
    SELECT CASE WHEN EXISTS (
        SELECT 1 FROM AppointmentResource ar
        JOIN Appointments existing ON existing.Id = ar.AppointmentId
        JOIN Appointments requested ON requested.Id = NEW.AppointmentId
        WHERE ar.ResourceId = NEW.ResourceId AND existing.Status <> 1 AND requested.Status <> 1
          AND existing.Id <> requested.Id
          AND julianday(requested.Start) < julianday(existing.End)
          AND julianday(requested.End) > julianday(existing.Start)
    ) THEN RAISE(ABORT, 'Resource is already allocated during this time.') END;
END;


CREATE TABLE IF NOT EXISTS AuditLogs (
    AuditLogId INTEGER PRIMARY KEY AUTOINCREMENT,
    UserId INTEGER NOT NULL REFERENCES Users(Id),
    Action TEXT NOT NULL CHECK (length(trim(Action)) > 0),
    Timestamp TEXT NOT NULL
);
