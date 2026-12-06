using System;
using System.Globalization;
using System.Linq;

public partial class Program
{
    private static UserAccount? Authenticate(AuthenticationService authentication)
    {
        while (true)
        {
            Console.WriteLine("\n--- Welcome ---\n\n1. Log in\n2. Register\n0. Exit\n");
            string choice = ReadRequired("Choose an option: ");
            if (choice == "0") return null;
            if (choice == "2")
            {
                try
                {
                    UserRole role = ReadRole();
                    int? professionalId = null;
                    PatientRegistrationData? patientDetails = null;
                    int? existingPatientId = null;
                    string fullName;
                    if (role == UserRole.Doctor)
                    {
                        var professionals = authentication.ListProfessionals();
                        Console.WriteLine("\n--- Doctor account setup ---\n\nChoose an existing professional or create a new record.\n");
                        foreach (var professional in professionals)
                            Console.WriteLine($"  ID: {professional.Id}  |  {professional.Title} {professional.FirstName} {professional.LastName}  |  {professional.Specialty}");
                        Console.Write("\nProfessional ID or N for a new record: ");
                        string professionalChoice = Console.ReadLine()?.Trim() ?? throw new OperationCanceledException();
                        MedicalProfessional linkedProfessional;
                        if (string.Equals(professionalChoice, "N", StringComparison.OrdinalIgnoreCase))
                        {
                            Console.WriteLine("Enter the information for your new doctor/professional record.");
                            linkedProfessional = authentication.CreateProfessional(
                                ReadRequired("First name: "), ReadRequired("Last name: "),
                                ReadRequired("Professional title (e.g. Dr.): "),
                                ReadRequired("Specialty: "));
                        }
                        else
                        {
                            while (true)
                            {
                                if (int.TryParse(professionalChoice, out int selectedId) && selectedId > 0)
                                {
                                    MedicalProfessional? selectedProfessional = authentication.FindProfessionalById(selectedId);
                                    if (selectedProfessional is not null)
                                    {
                                        linkedProfessional = selectedProfessional;
                                        break;
                                    }
                                }
                                Console.WriteLine("Enter one of the listed Professional IDs, or N to create a new record.");
                                professionalChoice = ReadRequired("Professional ID or N: ");
                                if (string.Equals(professionalChoice, "N", StringComparison.OrdinalIgnoreCase))
                                {
                                    linkedProfessional = authentication.CreateProfessional(
                                        ReadRequired("First name: "), ReadRequired("Last name: "),
                                        ReadRequired("Professional title (e.g. Dr.): "),
                                        ReadRequired("Specialty: "));
                                    break;
                                }
                            }
                        }
                        professionalId = linkedProfessional.Id;
                        fullName = $"{linkedProfessional.FirstName} {linkedProfessional.LastName}";
                    }
                    else if (role == UserRole.Patient)
                    {
                        Console.WriteLine("\n--- Patient account setup ---\n\nEnter your RAMQ or insurance number. If it matches an existing patient record without an account, that record will be linked.");
                        Console.WriteLine("An insurance number already linked to another account cannot be registered again.");
                        string verificationType;
                        while (true)
                        {
                            verificationType = ReadRequired("Number type (1 = RAMQ, 2 = insurance, 3 = no number): ");
                            if (verificationType is "1" or "2" or "3") break;
                            Console.WriteLine("Choose 1, 2, or 3.");
                        }
                        string? ramqOrInsurance = verificationType == "3" ? null :
                            ReadRequired(verificationType == "1" ? "RAMQ number: " : "Insurance number (positive whole number): ");
                        int? insuranceNumber = null;
                        if (verificationType == "2" &&
                            (!int.TryParse(ramqOrInsurance, out int parsedInsurance) || parsedInsurance <= 0))
                            throw new ArgumentException("Insurance number must be a positive whole number.");
                        if (verificationType == "2") insuranceNumber = int.Parse(ramqOrInsurance!, CultureInfo.InvariantCulture);
                        Patient? matchingPatient = verificationType == "1"
                            ? authentication.FindPatientByRamqNumber(ramqOrInsurance!)
                            : null;
                        if (verificationType == "2")
                            matchingPatient = authentication.FindPatientByInsuranceNumber(insuranceNumber!.Value);
                        if (matchingPatient is not null)
                        {
                            if (authentication.HasPatientAccount(matchingPatient.Id))
                                throw new ArgumentException("That insurance number is already linked to an account. You cannot register another account with it.");
                            existingPatientId = matchingPatient.Id;
                            fullName = matchingPatient.Name;
                            Console.WriteLine($"Found patient record {matchingPatient.Id} for {matchingPatient.Name}. Your account will link to this record.");
                        }
                        else
                        {
                            if (insuranceNumber is not null)
                                Console.WriteLine("No existing patient record matched that number. Enter the details for a new patient profile.");
                            string firstName = ReadRequired("First name: ");
                            string lastName = ReadRequired("Last name: ");
                            DateTime dateOfBirth = ReadDate("Date of birth");
                            string phone = ReadRequired("Phone number: ");
                            string? ramq = verificationType == "1" ? ramqOrInsurance :
                                ReadOptional("RAMQ number (optional): ");
                            patientDetails = new PatientRegistrationData(firstName, lastName,
                                dateOfBirth, phone, ramq, insuranceNumber);
                            fullName = $"{firstName.Trim()} {lastName.Trim()}";
                        }
                    }
                    else
                    {
                        fullName = ReadRequired("Full name: ");
                    }
                    string username = ReadRequired("Username: ");
                    string password = ReadRequired("Password: ");
                    UserAccount created = authentication.Register(fullName, username, password, role,
                        professionalId, patientDetails, existingPatientId);
                    Console.WriteLine($"Registered {created.FullName} (User ID {created.Id}, {DisplayRole(created.Role)}" +
                        (created.PatientId is int linkedPatientId ? $", linked Patient ID {linkedPatientId})." : ")."));
                    if (patientDetails is not null && created.PatientId is int patientId)
                        AuditService.RecordForUser(created.Id, "Registered patient", patientId);
                    if (role == UserRole.Doctor && professionalId is int doctorId)
                        AuditService.RecordForUser(created.Id, "Registered professional account for", doctorId);
                    return created;
                }
                catch (ArgumentException error) { Console.WriteLine(error.Message); }
                continue;
            }
            if (choice == "1")
            {
                string username = ReadRequired("Username: ");
                string password = ReadRequired("Password: ");
                UserAccount? user = authentication.Login(username, password);
                if (user is not null) return user;
                Console.WriteLine("Invalid username or password.");
                continue;
            }
            Console.WriteLine("Choose 1, 2, or 0.");
        }
    }

    private static UserRole ReadRole()
    {
        while (true)
        {
            Console.WriteLine("Role: 1. Doctor  2. Clinic staff  3. Patient");
            switch (ReadRequired("Choose a role: "))
            {
                case "1": return UserRole.Doctor;
                case "2": return UserRole.ClinicStaff;
                case "3": return UserRole.Patient;
                default: Console.WriteLine("Choose 1, 2, or 3."); break;
            }
        }
    }

    private static string DisplayRole(UserRole role) => role switch
    {
        UserRole.ClinicStaff => "Clinic staff",
        _ => role.ToString()
    };
}
