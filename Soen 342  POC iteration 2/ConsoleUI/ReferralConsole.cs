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

        string? specialty = ReadRequired("Requested specialty (blank if none): ");
        string? requested = ReadRequired("Requested professional name (blank if none): ");
        if (string.IsNullOrWhiteSpace(specialty) && string.IsNullOrWhiteSpace(requested))
            throw new ArgumentException("Enter a requested specialty or requested professional name.");
        string reason = ReadRequired("Clinical reason: ");
        string priority = ReadRequired("Priority (blank for Normal): ");
        string chosenPriority = string.IsNullOrWhiteSpace(priority) ? "Normal" : priority;
        var referral = doctor is not null
            ? referrals.CreateByDoctor(patient.Id, professionalId!.Value, specialty, requested, reason, chosenPriority)
            : referrals.CreateExternal(patient.Id, external!, specialty, requested, reason, chosenPriority);
        Console.WriteLine($"Referral {referral.Id} created for {patient.Name}.");
    }

    private static void ViewAndUpdateReferrals(ReferralService referrals, PatientService patients)
    {
        Patient? patient = SelectPatient(patients);
        if (patient is null) return;
        ShowPatientReferrals(referrals, patient.Id);
        var records = referrals.GetForPatient(patient.Id);
        if (records.Length == 0) return;
        int id = ReadPositiveInteger("Referral ID to update: ");
        string status = ReadRequired("New status (Pending, Accepted, Rejected, Completed): ");
        var updated = referrals.UpdateStatus(patient.Id, id, status);
        Console.WriteLine($"Referral {updated.Id} status updated to {updated.Status}.");
    }

    private static void ShowPatientReferrals(ReferralService referrals, int patientId)
    {
        if (patientId <= 0) throw new InvalidOperationException("This account is not linked to a patient record.");
        var items = referrals.GetForPatient(patientId);
        Console.WriteLine("\n--- Patient referrals ---");
        if (items.Length == 0) { Console.WriteLine("No referrals found."); return; }
        foreach (var item in items)
            Console.WriteLine($"ID {item.Id} | {item.RequestedSpecialty ?? item.RequestedProfessionalName} | {item.Priority} | {item.Status}");
    }
}
