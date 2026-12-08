using System.ComponentModel.DataAnnotations;

namespace ClinicSystem.Models
{
    public class Appointment
    {
        public int AppointmentId { get; set; }

        [Required(ErrorMessage = "Please select a patient.")]
        [Display(Name = "Patient")]
        public int PatientId { get; set; }

        [Required(ErrorMessage = "Please select a doctor.")]
        [Display(Name = "Doctor")]
        public int DoctorId { get; set; }

        [Required(ErrorMessage = "Appointment date and time is required.")]
        [DataType(DataType.DateTime)]
        [Display(Name = "Date & Time")]
        public DateTime AppointmentDate { get; set; }

        [Required(ErrorMessage = "Reason for visit is required.")]
        [StringLength(200)]
        public string Reason { get; set; }

        // New bookings wait for the doctor to accept or decline them
        [Required, StringLength(20)]
        public string Status { get; set; } = AppointmentStatus.Pending;

        [StringLength(500)]
        public string Notes { get; set; }

        // Written by the doctor, visible to the patient
        [StringLength(500)]
        [Display(Name = "Doctor's Comment")]
        public string DoctorComment { get; set; }

        [StringLength(500)]
        public string Prescription { get; set; }

        // Filled in by the store for display
        public Patient Patient { get; set; }
        public Doctor Doctor { get; set; }
    }

    public static class AppointmentStatus
    {
        public const string Pending = "Pending";
        public const string Accepted = "Accepted";
        public const string Declined = "Declined";
        public const string Completed = "Completed";
        public const string Cancelled = "Cancelled";

        public static readonly string[] All = { Pending, Accepted, Declined, Completed, Cancelled };
    }
}
