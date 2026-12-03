using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

public sealed class AuthenticationService
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 100_000;
    private readonly UserGateway users;
    private readonly PatientService patients;
    private readonly MedicalProfessionalMapper professionals;

    public AuthenticationService(UserGateway users, PatientService patients,
        MedicalProfessionalMapper professionals)
    {
        this.users = users ?? throw new ArgumentNullException(nameof(users));
        this.patients = patients ?? throw new ArgumentNullException(nameof(patients));
        this.professionals = professionals ?? throw new ArgumentNullException(nameof(professionals));
    }

    public UserAccount Register(string fullName, string username, string password, UserRole role,
        int? professionalId = null, PatientRegistrationData? patientDetails = null,
        int? existingPatientId = null)
    {
        if (string.IsNullOrWhiteSpace(fullName)) throw new ArgumentException("Full name is required.", nameof(fullName));
        if (string.IsNullOrWhiteSpace(username)) throw new ArgumentException("Username is required.", nameof(username));
        if (string.IsNullOrEmpty(password)) throw new ArgumentException("Password is required.", nameof(password));
        if (!Enum.IsDefined(role)) throw new ArgumentOutOfRangeException(nameof(role));
        if (role == UserRole.Doctor && (professionalId is null || professionals.FindById(professionalId.Value) is null))
            throw new ArgumentException("Select an existing professional record for a doctor account.", nameof(professionalId));
        if (role != UserRole.Doctor && professionalId is not null)
            throw new ArgumentException("Only doctor accounts can be linked to a professional record.", nameof(professionalId));
        if (role == UserRole.Patient && (patientDetails is null) == (existingPatientId is null))
            throw new ArgumentException("Provide new patient details or link one existing patient record.", nameof(patientDetails));
        if (role != UserRole.Patient && (patientDetails is not null || existingPatientId is not null))
            throw new ArgumentException("Patient details can only be supplied for patient accounts.", nameof(patientDetails));
        if (users.FindByUsername(username.Trim()) is not null)
            throw new ArgumentException("That username is already taken.", nameof(username));

        int? patientId = null;
        if (role == UserRole.Patient)
        {
            if (existingPatientId is int linkedId)
            {
                Patient linkedPatient = patients.FindById(linkedId)
                    ?? throw new ArgumentException("The patient record to link was not found.", nameof(existingPatientId));
                if (users.HasPatientAccount(linkedId))
                    throw new ArgumentException("That patient record already has a login account.", nameof(existingPatientId));
                fullName = linkedPatient.Name;
                patientId = linkedId;
            }
            else
            {
                patientId = patients.RegisterPatient(patientDetails!).Id;
            }
        }
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        string hash = Convert.ToBase64String(HashPassword(password, salt));
        try
        {
            return users.Create(fullName.Trim(), username.Trim(), hash,
                Convert.ToBase64String(salt), role, patientId, professionalId);
        }
        catch (Microsoft.Data.Sqlite.SqliteException error) when (error.SqliteErrorCode == 19)
        {
            throw new ArgumentException(error.Message.Contains("UX_Users_PatientId", StringComparison.OrdinalIgnoreCase)
                ? "That patient record already has a login account."
                : error.Message.Contains("RamqNumber", StringComparison.OrdinalIgnoreCase)
                    ? "That RAMQ number is already registered."
                    : error.Message.Contains("InsuranceNumber", StringComparison.OrdinalIgnoreCase)
                        ? "That private insurance number is already registered."
                        : "That username is already taken.", nameof(username), error);
        }
    }

    public Patient? FindPatientByRamqNumber(string number) => patients.FindByRamqNumber(number);
    public Patient? FindPatientByInsuranceNumber(string number) => patients.FindByInsuranceNumber(number);
    public bool HasPatientAccount(int patientId) => users.HasPatientAccount(patientId);

    public UserAccount? Login(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password)) return null;
        var stored = users.FindByUsername(username.Trim());
        if (stored is null) return null;
        byte[] salt = Convert.FromBase64String(stored.Salt);
        byte[] expected = Convert.FromBase64String(stored.Hash);
        byte[] actual = HashPassword(password, salt);
        return CryptographicOperations.FixedTimeEquals(expected, actual) ? stored.Account : null;
    }

    public UserAccount[] ListUsers() => users.FindAll().ToArray();
    public MedicalProfessional[] ListProfessionals() => professionals.FindAll().ToArray();
    public MedicalProfessional? FindProfessionalById(int id) => professionals.FindById(id);
    public MedicalProfessional CreateProfessional(string firstName, string lastName,
        string title, string specialty)
    {
        if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName) ||
            string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(specialty))
            throw new ArgumentException("First name, last name, title, and specialty are required.");
        return professionals.Save(new MedicalProfessional
        {
            FirstName = firstName.Trim(), LastName = lastName.Trim(),
            Title = title.Trim(), Specialty = specialty.Trim()
        });
    }

    private static byte[] HashPassword(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, Iterations,
            HashAlgorithmName.SHA256, HashSize);
}
