using ClinicSystem.Data;
using ClinicSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClinicSystem.Controllers
{
    // Patient-only area: a patient can only see and change their own record and appointments
    [Authorize(Roles = "Patient")]
    public class PortalController : Controller
    {
        private readonly ClinicStore _store;

        public PortalController(ClinicStore store)
        {
            _store = store;
        }

        private bool TryGetPatientId(out int patientId) =>
            int.TryParse(User.FindFirst("PatientId")?.Value, out patientId);

        public IActionResult Index()
        {
            if (!TryGetPatientId(out var patientId)) return Forbid();

            var patient = _store.GetPatient(patientId);
            if (patient == null) return NotFound();

            return View(patient);
        }

        // Book an appointment: choose a doctor, a date and time, and a reason
        [HttpGet]
        public IActionResult Book(int? doctorId = null)
        {
            ViewBag.Doctors = _store.GetDoctors();
            return View(new BookAppointmentViewModel
            {
                DoctorId = doctorId,
                AppointmentDate = DateTime.Today.AddDays(1).AddHours(9)
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public IActionResult Book(BookAppointmentViewModel model)
        {
            if (!TryGetPatientId(out var patientId)) return Forbid();

            if (model.DoctorId.HasValue && _store.GetDoctor(model.DoctorId.Value) == null)
                ModelState.AddModelError(nameof(model.DoctorId), "Please choose a doctor from the list.");

            if (model.AppointmentDate.HasValue && model.AppointmentDate.Value < DateTime.Now)
                ModelState.AddModelError(nameof(model.AppointmentDate), "Please choose a date and time in the future.");

            Appointment appointment = null;
            if (ModelState.IsValid)
            {
                // The patient always comes from the login, so nobody can book for someone else
                appointment = new Appointment
                {
                    PatientId = patientId,
                    DoctorId = model.DoctorId.Value,
                    AppointmentDate = model.AppointmentDate.Value,
                    Reason = model.Reason.Trim(),
                    Status = AppointmentStatus.Pending
                };

                if (_store.HasConflict(appointment))
                    ModelState.AddModelError(nameof(model.AppointmentDate),
                        "That doctor is already booked at that time. Please pick another time.");
            }

            if (!ModelState.IsValid)
            {
                ViewBag.Doctors = _store.GetDoctors();
                return View(model);
            }

            _store.AddAppointment(appointment);
            TempData["Success"] = "Appointment requested. It shows as Pending until the doctor accepts it.";
            return RedirectToAction(nameof(Index));
        }

        // Cancel one of your own upcoming appointments
        [HttpPost, ValidateAntiForgeryToken]
        public IActionResult Cancel(int id)
        {
            if (!TryGetPatientId(out var patientId)) return Forbid();

            if (_store.CancelPatientAppointment(id, patientId))
                TempData["Success"] = "Appointment cancelled.";
            else
                TempData["Error"] = "That appointment can't be cancelled.";

            return RedirectToAction(nameof(Index));
        }
    }
}
