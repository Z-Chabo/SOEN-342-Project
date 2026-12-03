public enum UserRole
{
    Doctor,
    ClinicStaff,
    Patient
}

public sealed record UserAccount(int Id, string FullName, string Username,
    UserRole Role, int? PatientId = null, int? ProfessionalId = null);

public sealed record UserCredential(UserAccount Account, string Hash, string Salt);
