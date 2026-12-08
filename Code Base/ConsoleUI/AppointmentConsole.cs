using System;
using System.Globalization;
using System.Linq;

public partial class Program
{
    private static void CancelAppointment(AppointmentService appointments)
    {
        Console.WriteLine("\n--- Cancel an appointment ---\n");
        while (true)
        {
            try
            {
                int id = int.Parse(ReadRequired("Appointment ID to cancel: "));
                appointments.CancelAppointment(id);
                Console.WriteLine($"\nAppointment {id} cancelled.\n");
                return;
            }
            catch (FormatException) { Console.WriteLine("Enter a numeric appointment ID.\n"); }
            catch (OverflowException) { Console.WriteLine("Enter a numeric appointment ID in the valid range.\n"); }
            catch (ArgumentException error) { Console.WriteLine(error.Message + " Try again.\n"); }
        }
    }

    private static void RegisterPatientArrival(AppointmentService appointments,
        AvailabilityService availability)
    {
        DateTime today = DateTime.Today;
        Appointment[] todaysAppointments = appointments.GetAppointmentsForDate(today);
        Console.WriteLine($"\n--- Appointments for {today:yyyy-MM-dd} ---\n");
        if (todaysAppointments.Length == 0)
        {
            Console.WriteLine("There are no booked appointments today.\n");
            return;
        }
        for (int index = 0; index < todaysAppointments.Length; index++)
        {
            Appointment appointment = todaysAppointments[index];
            var professional = availability.FindProfessionalById(appointment.ProfessionalId);
            string clinician = professional is null ? $"Professional ID {appointment.ProfessionalId}" :
                $"{professional.Title} {professional.FirstName} {professional.LastName}";
            string arrival = appointment.Arrived
                ? $"Arrived at {appointment.ArrivalTime:HH:mm}"
                : "Not arrived";
            Console.WriteLine($"  {index + 1}. {appointment.Patient.Name}  |  " +
                $"{appointment.Start:HH:mm}  |  {clinician}  |  " +
                $"{ClinicName(availability, appointment.ClinicLocationId)}  |  {arrival}");
        }
        int selection;
        while (true)
        {
            if (int.TryParse(ReadRequired("Select an appointment number (0 to cancel): "), out selection)
                && selection >= 0 && selection <= todaysAppointments.Length) break;
            Console.WriteLine($"Enter a number from 0 to {todaysAppointments.Length}.");
        }
        if (selection == 0 || selection > todaysAppointments.Length) return;
        Appointment selected = todaysAppointments[selection - 1];
        if (selected.Arrived)
        {
            Console.WriteLine("Arrival has already been recorded for this appointment.\n");
            return;
        }
        Console.WriteLine($"Register {selected.Patient.Name} as arrived for the {selected.Start:HH:mm} appointment?");
        if (!string.Equals(ReadRequired("Confirm (y/n): "), "y", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("Arrival was not recorded.\n");
            return;
        }
        Appointment arrivedAppointment = appointments.RegisterArrival(selected.Id);
        Console.WriteLine($"Arrival recorded at {arrivedAppointment.ArrivalTime:HH:mm}.\n");
    }

    private static void BookAppointment(AvailabilityService availability,
        AppointmentService appointments, PatientService patients, WaitlistService waitlist,
        UserAccount? patientAccount = null, ReferralService? referrals = null)
    {
        Console.WriteLine("\n--- Book an appointment ---\n");
        Patient? patient = SelectPatient(patients, patientAccount);
        if (patient is null) return;
        if (!TrySelectAvailableSlot(availability, out int professionalId, out DateTime requestedTime))
        {
            OfferWaitlist(availability, waitlist, patient);
            return;
        }
        int? referralId = SelectAppointmentReferral(referrals, patient.Id, availability);
        var appointment = appointments.BookAppointment(patient, professionalId, requestedTime, referralId);
        Console.WriteLine($"\nAppointment booked.\nAppointment ID: {appointment.Id}\nPatient: {appointment.Patient.Name}\nTime: {appointment.Start:yyyy-MM-dd HH:mm}\nClinic: {ClinicName(availability, appointment.ClinicLocationId)}\n");
    }

    private static int? SelectAppointmentReferral(ReferralService? referrals, int patientId, AvailabilityService availability)
    {
        var choices = referrals?.GetForPatient(patientId) ?? Array.Empty<Referral>();
        if (choices.Length == 0) return null;
        Console.WriteLine("\nAvailable referrals:");
        foreach (var referral in choices)
            Console.WriteLine($"  {referral.Id}. {DescribeReferralTarget(referral, availability)} ({referral.Status})");
        while (true)
        {
            string? input = ReadOptional("Referral ID to link (blank for none): ");
            if (input is null) return null;
            if (int.TryParse(input, out int id) && choices.Any(r => r.Id == id)) return id;
            Console.WriteLine("Choose a listed referral ID, or leave blank.");
        }
    }

    private static void ReschedulePatientAppointment(AvailabilityService availability,
        AppointmentService appointments, UserAccount user)
    {
        if (user.PatientId is not int patientId)
            throw new InvalidOperationException("This account is not linked to a patient record.");
        var current = SelectBookedAppointment(appointments.GetAppointmentsForPatient(patientId), "your", availability);
        if (current is null || !TrySelectAvailableSlot(availability, out int professionalId, out DateTime newTime,
            "Choose a replacement appointment")) return;
        var replacement = appointments.RescheduleAppointment(current.Id, professionalId, newTime);
        Console.WriteLine($"\nAppointment {current.Id} was cancelled and replaced.\nNew appointment ID: {replacement.Id}\nNew time: {replacement.Start:yyyy-MM-dd HH:mm}\nClinic: {ClinicName(availability, replacement.ClinicLocationId)}\n");
    }

    private static void RescheduleAdminAppointment(AvailabilityService availability,
        AppointmentService appointments, PatientService patients)
    {
        Console.WriteLine("\n--- Reschedule a patient's appointment ---\n");
        Console.WriteLine("First, select the patient whose appointment you want to reschedule.\n");
        Patient? patient = SelectPatient(patients);
        if (patient is null) return;
        Console.WriteLine($"\nSelected patient: {patient.Name}\n");
        var current = SelectBookedAppointment(appointments.GetAppointmentsForPatient(patient.Id), patient.Name + "'s", availability);
        if (current is null || !TrySelectAvailableSlot(availability, out int professionalId, out DateTime newTime,
            "Choose a replacement appointment")) return;
        var replacement = appointments.RescheduleAppointment(current.Id, professionalId, newTime);
        Console.WriteLine($"\nAppointment {current.Id} was cancelled and replaced.\nNew appointment ID: {replacement.Id}\nNew time: {replacement.Start:yyyy-MM-dd HH:mm}\nClinic: {ClinicName(availability, replacement.ClinicLocationId)}\n");
    }

    private static Appointment? SelectBookedAppointment(Appointment[] appointments, string owner,
        AvailabilityService availability)
    {
        var booked = appointments.Where(a => a.Status == AppointmentStatus.Booked)
            .OrderBy(a => a.Start).ToArray();
        if (booked.Length == 0)
        {
            Console.WriteLine($"There are no booked appointments for {owner} patient record.");
            return null;
        }
        Console.WriteLine("\n--- Select the appointment to reschedule ---\n");
        Console.WriteLine("Enter the appointment ID to cancel and replace with a new appointment:\n");
        foreach (var appointment in booked)
            Console.WriteLine($"  Appointment ID: {appointment.Id}  |  {appointment.Start:yyyy-MM-dd HH:mm} - {appointment.End:HH:mm}  |  Professional ID: {appointment.ProfessionalId}  |  {ClinicName(availability, appointment.ClinicLocationId)}");
        while (true)
        {
            Console.Write("\nAppointment ID to cancel (0 to return): ");
            string? input = Console.ReadLine()?.Trim();
            if (input is null || input == "0") return null;
            if (int.TryParse(input, out int id))
            {
                var selected = booked.FirstOrDefault(a => a.Id == id);
                if (selected is not null) return selected;
            }
            Console.WriteLine("Enter one of the listed appointment IDs, or 0 to return.");
        }
    }
}
