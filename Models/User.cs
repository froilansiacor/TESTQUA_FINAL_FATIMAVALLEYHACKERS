using System.ComponentModel.DataAnnotations;

namespace ClinicSystem.Models
{
    public class User
    {
        public int UserId { get; set; }

        [Required, StringLength(50)]
        public string Username { get; set; }

        // SHA-256 hash (hex) of the password. Never store plain text.
        [Required, StringLength(100)]
        public string PasswordHash { get; set; }

        [Required, StringLength(100)]
        public string FullName { get; set; }

        // "Admin", "Doctor" or "Patient"
        [Required, StringLength(20)]
        public string Role { get; set; } = "Patient";

        // Only set for Patient accounts: links the login to a patient record
        public int? PatientId { get; set; }

        // Only set for Doctor accounts: links the login to a doctor record
        public int? DoctorId { get; set; }
    }

    public class LoginViewModel
    {
        [Required(ErrorMessage = "Username is required.")]
        public string Username { get; set; }

        [Required(ErrorMessage = "Password is required.")]
        [DataType(DataType.Password)]
        public string Password { get; set; }

        // "Admin", "Doctor" or "Patient" (chosen on the previous screen)
        public string Role { get; set; }
    }
}
