using System;
using System.Globalization;
using System.Linq;

public partial class Program
{
    private static void ShowDoctorAppointments(AppointmentService appointments,
        AvailabilityService availability, UserAccount user)
    {
        if (user.ProfessionalId is not int professionalId)
            throw new InvalidOperationException("This doctor account is not linked to a professional record.");
        var booked = appointments.GetAppointmentsForProfessional(professionalId)
            .Where(appointment => appointment.Status == AppointmentStatus.Booked).ToArray();
        if (booked.Length == 0)
        {
            Console.WriteLine("You have no booked appointments.");
            return;
        }
        var professional = availability.FindProfessionalById(professionalId);
        string doctorName = professional is null ? user.FullName :
            $"{professional.Title} {professional.FirstName} {professional.LastName}";
        Console.WriteLine($"\n--- Booked appointments for {doctorName} ---\n");
        foreach (var appointment in booked)
            Console.WriteLine($"  ID: {appointment.Id}  |  Patient: {appointment.Patient.Name}  |  " +
                $"{appointment.DateTime:yyyy-MM-dd HH:mm} - {appointment.End:HH:mm}  |  " +
                $"{ClinicName(availability, appointment.ClinicLocationId)}");
    }

    private static void FinalizeAppointment(AppointmentService service, AvailabilityService availability,
        string? doctorName = null, int? professionalId = null)
    {
        var doctors = professionalId is int linkedId
            ? new[] { availability.FindProfessionalById(linkedId) }.Where(p => p is not null).Cast<MedicalProfessional>().ToArray()
            : availability.SearchProfessionalsByName(doctorName ?? ReadRequired("Doctor name: "));
        if (doctors.Length == 0)
        {
            Console.WriteLine("No doctors found with that name.");
            return;
        }
        Console.WriteLine("\nSelect a professional:\n");
        for (int i = 0; i < doctors.Length; i++)
            Console.WriteLine($"  {i + 1}. {doctors[i].FirstName} {doctors[i].LastName}  |  {doctors[i].Specialty}  |  ID: {doctors[i].Id}");
        int choice = 1;
        if (doctors.Length > 1)
            while (!int.TryParse(ReadRequired("Choose a doctor (option number): "), out choice) || choice < 1 || choice > doctors.Length)
                Console.WriteLine("Choose a doctor from the list.");
        int selectedProfessionalId = doctors[choice - 1].Id;
        while (true)
        {
            var appointments = service.GetAppointmentsForProfessional(selectedProfessionalId)
                .Where(a => a.Status == AppointmentStatus.Booked).ToArray();
            if (appointments.Length == 0)
            {
                Console.WriteLine("No appointments awaiting finalization for this doctor.");
                return;
            }
            Console.WriteLine("\n--- Appointments to finalize ---\n");
            foreach (var appointment in appointments)
                Console.WriteLine($"  ID: {appointment.Id}  |  {appointment.Patient.Name}  |  {appointment.DateTime:yyyy-MM-dd HH:mm} - {appointment.End:HH:mm}  |  {ClinicName(availability, appointment.ClinicLocationId)}  |  {appointment.Status}");
            Console.Write("\nAppointment ID to finalize (blank to list again, 0 to return): ");
            string? input = Console.ReadLine();
            if (input is null || input.Trim() == "0") return;
            if (string.IsNullOrWhiteSpace(input)) continue;
            if (!int.TryParse(input, out int appointmentId) || appointmentId <= 0)
            {
                Console.WriteLine("Enter a positive numeric appointment ID.");
                continue;
            }
            if (!appointments.Any(a => a.Id == appointmentId))
            {
                Console.WriteLine("Select a booked appointment from this doctor's list.");
                continue;
            }
            Console.WriteLine("\nEnter consultation details. Leave a field blank if it does not apply.\n");
            string? observations = ReadConsultationField("Observations");
            string? diagnosis = ReadConsultationField("Diagnoses");
            string? treatment = ReadConsultationField("Treatment recommendations");
            string? followUp = ReadConsultationField("Follow-up requirements");
            string? notes = ReadConsultationField("Additional notes");
            service.FinalizeAppointment(appointmentId, observations, diagnosis, treatment, followUp, notes);
            Console.WriteLine($"\nAppointment {appointmentId} finalized and marked Completed.\nConsultation details were saved with the appointment.\n");
            return;
        }
    }

    private static void ViewPatientFiles(AppointmentService appointments, PatientService patients,
        AvailabilityService availability, UserAccount doctor)
    {
        if (doctor.Role != UserRole.Doctor || doctor.ProfessionalId is not int professionalId ||
            availability.FindProfessionalById(professionalId) is null)
            throw new InvalidOperationException("Only a doctor linked to a professional record can view patient files.");
        Console.WriteLine("\n--- View patient files ---\n");
        var matches = SearchPatients(patients);
        if (matches is null) return;
        if (matches.Count == 0)
        {
            Console.WriteLine("\nNo matching patients found.\n");
            return;
        }
        ShowPatientSearchResults(matches);
        Console.WriteLine("\nEnter 0 to return.\n");
        Patient? selectedPatient = null;
        while (selectedPatient is null)
        {
            Console.Write("Patient ID to open: ");
            string? input = Console.ReadLine()?.Trim();
            if (input is null || input == "0") return;
            if (int.TryParse(input, out int patientId))
                selectedPatient = matches.FirstOrDefault(patient => patient.Id == patientId);
            if (selectedPatient is null) Console.WriteLine("Enter a Patient ID from the list, or 0 to return.");
        }
        var completed = appointments.GetAppointmentsForPatient(selectedPatient.Id)
            .Where(appointment => appointment.Status == AppointmentStatus.Completed)
            .OrderByDescending(appointment => appointment.DateTime).ToArray();
        if (completed.Length == 0)
        {
            Console.WriteLine($"\nNo completed appointments found for {selectedPatient.Name}.\n");
            return;
        }
        Console.WriteLine($"\n--- Completed appointments for {selectedPatient.Name} ---\n");
        foreach (var appointment in completed)
        {
            var professional = availability.FindProfessionalById(appointment.ProfessionalId);
            string clinician = professional is null ? $"Professional ID {appointment.ProfessionalId}" :
                $"{professional.Title} {professional.FirstName} {professional.LastName}";
            Console.WriteLine($"  Appointment ID: {appointment.Id}  |  {appointment.DateTime:yyyy-MM-dd HH:mm}  |  {clinician}  |  {ClinicName(availability, appointment.ClinicLocationId)}");
        }
        while (true)
        {
            Console.Write("\nAppointment ID to open (0 to return): ");
            string? input = Console.ReadLine()?.Trim();
            if (input is null || input == "0") return;
            if (!int.TryParse(input, out int appointmentId))
            {
                Console.WriteLine("Enter a numeric appointment ID from the list.");
                continue;
            }
            var selected = completed.FirstOrDefault(appointment => appointment.Id == appointmentId);
            if (selected is null)
            {
                Console.WriteLine("Choose a completed appointment from this patient's list.");
                continue;
            }
            AuditService.Record("Accessed clinical record for appointment", selected.Id);
            Console.WriteLine($"\n--- Consultation notes for appointment {selected.Id} ---\n");
            PrintClinicalField("Observations", selected.Observations);
            PrintClinicalField("Diagnoses", selected.Diagnosis);
            PrintClinicalField("Treatment recommendations", selected.TreatmentRecommendations);
            PrintClinicalField("Follow-up requirements", selected.FollowUpRequirements);
            PrintClinicalField("Additional notes", selected.AdditionalNotes);
            Console.WriteLine();
            return;
        }
    }

    private static void PrintClinicalField(string label, string? value) =>
        Console.WriteLine($"{label}:\n  {(string.IsNullOrWhiteSpace(value) ? "Not recorded" : value)}\n");

    private static string? ReadConsultationField(string label)
    {
        Console.Write($"{label}: ");
        string? value = Console.ReadLine();
        if (value is null) throw new OperationCanceledException();
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
