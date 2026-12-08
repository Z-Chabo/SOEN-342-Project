using System;
using System.Linq;

public partial class Program
{
    private static void CreateReferral(ReferralService referrals, PatientService patients,
        AvailabilityService availability, UserAccount? doctor = null, bool externalOnly = false)
    {
        Patient? patient = SelectPatient(patients);
        if (patient is null) return;
        int? professionalId = null; string? external = null;
        if (doctor is not null)
        {
            professionalId = doctor.ProfessionalId
                ?? throw new InvalidOperationException("This doctor account is not linked to a professional record.");
        }
        else
        {
            if (!externalOnly) throw new InvalidOperationException("Only doctors may issue internal referrals.");
            external = ReadRequired("External referring professional name: ");
        }

        var (specialty, requestedProfessionalId) = SelectReferralTarget(availability);
        string reason = ReadRequired("Clinical reason: ");
        string chosenPriority = ReadOptional("Priority (blank for Normal): ") ?? "Normal";
        var referral = doctor is not null
            ? referrals.CreateByDoctor(patient.Id, professionalId!.Value, specialty, reason, chosenPriority, requestedProfessionalId)
            : referrals.CreateExternal(patient.Id, external!, specialty, reason, chosenPriority, requestedProfessionalId);
        Console.WriteLine($"Referral {referral.Id} created for {patient.Name}.");
    }

    private static (string Specialty, int? ProfessionalId) SelectReferralTarget(AvailabilityService availability)
    {
        while (true)
        {
            string choice = ReadRequired("Refer to (1 = specialty, 2 = specific professional): ");
            if (choice == "1") return (ReadRequired("Requested specialty: "), null);
            if (choice != "2")
            {
                Console.WriteLine("Choose 1 or 2.");
                continue;
            }

            var professionals = availability.SearchProfessionalsByName("");
            if (professionals.Length == 0)
            {
                Console.WriteLine("No professionals are registered yet. Choose a specialty instead.");
                continue;
            }
            foreach (var professional in professionals)
                Console.WriteLine($"  ID {professional.Id} | {professional.Title} {professional.FirstName} {professional.LastName} | {professional.Specialty}");
            while (true)
            {
                int id = ReadPositiveInteger("Requested professional ID: ");
                var target = professionals.SingleOrDefault(p => p.Id == id);
                if (target is null)
                {
                    Console.WriteLine("Choose one of the listed professional IDs.");
                    continue;
                }
                Console.WriteLine($"Requested specialty: {target.Specialty} (from selected professional).");
                return (target.Specialty, target.Id);
            }
        }
    }

    private static string DescribeReferralTarget(Referral referral, AvailabilityService availability)
    {
        if (referral.RequestedProfessionalId is not int id) return referral.RequestedSpecialty;
        var professional = availability.FindProfessionalById(id);
        string name = professional is null ? $"Professional ID {id}" :
            $"{professional.Title} {professional.FirstName} {professional.LastName} (ID {id})";
        return $"{referral.RequestedSpecialty} | Requested professional: {name}";
    }

    private static void ViewAndUpdateReferrals(ReferralService referrals, PatientService patients,
        AvailabilityService availability)
    {
        Patient? patient = SelectPatient(patients);
        if (patient is null) return;
        ShowPatientReferrals(referrals, patient.Id, availability);
        var records = referrals.GetForPatient(patient.Id);
        if (records.Length == 0) return;
        int id = ReadPositiveInteger("Referral ID to update: ");
        string status = ReadRequired("New status (Pending, Accepted, Rejected, Completed): ");
        var updated = referrals.UpdateStatus(patient.Id, id, status);
        Console.WriteLine($"Referral {updated.Id} status updated to {updated.Status}.");
    }

    private static void ShowPatientReferrals(ReferralService referrals, int patientId, AvailabilityService availability)
    {
        if (patientId <= 0) throw new InvalidOperationException("This account is not linked to a patient record.");
        var items = referrals.GetForPatient(patientId);
        Console.WriteLine("\n--- Patient referrals ---");
        if (items.Length == 0) { Console.WriteLine("No referrals found."); return; }
        foreach (var item in items)
            Console.WriteLine($"ID {item.Id} | {DescribeReferralTarget(item, availability)} | {item.Priority} | {item.Status}");
    }
}
