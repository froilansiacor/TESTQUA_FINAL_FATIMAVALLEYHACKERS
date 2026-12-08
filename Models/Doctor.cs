using System.ComponentModel.DataAnnotations;

namespace ClinicSystem.Models
{
    public class Doctor
    {
        public int DoctorId { get; set; }

        [Required(ErrorMessage = "Doctor name is required.")]
        [StringLength(100)]
        [Display(Name = "Doctor")]
        public string FullName { get; set; }

        [Required, StringLength(80)]
        public string Specialty { get; set; }

        [Required, StringLength(20)]
        public string Phone { get; set; }

        [EmailAddress, StringLength(100)]
        public string Email { get; set; }
    }
}
