using ClinicSystem.Data;
using ClinicSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClinicSystem.Controllers
{
    // Doctor-only area: a doctor only ever sees and changes their own appointments
    [Authorize(Roles = "Doctor")]
    public class DoctorPortalController : Controller
    {
        private readonly ClinicStore _store;

        public DoctorPortalController(ClinicStore store)
        {
            _store = store;
        }

        private int DoctorId => int.TryParse(User.FindFirst("DoctorId")?.Value, out var id) ? id : 0;

        // Dashboard: pending requests first
        public IActionResult Index(string tab = "Pending")
        {
            var doctor = _store.GetDoctor(DoctorId);
            if (doctor == null) return Forbid();

            if (tab != "Accepted" && tab != "History" && tab != "All") tab = "Pending";

            var all = _store.GetDoctorAppointments(DoctorId);

            IEnumerable<Appointment> list = tab switch
            {
                "Accepted" => all.Where(a => a.Status == AppointmentStatus.Accepted).OrderBy(a => a.AppointmentDate),
                "History"  => all.Where(a => a.Status == AppointmentStatus.Completed
                                          || a.Status == AppointmentStatus.Declined
                                          || a.Status == AppointmentStatus.Cancelled)
                                 .OrderByDescending(a => a.AppointmentDate),
                "All"      => all.OrderByDescending(a => a.AppointmentDate),
                _          => all.Where(a => a.Status == AppointmentStatus.Pending).OrderBy(a => a.AppointmentDate)
            };

            ViewBag.Doctor = doctor;
            ViewBag.Tab = tab;
            ViewBag.PendingCount = all.Count(a => a.Status == AppointmentStatus.Pending);
            ViewBag.AcceptedCount = all.Count(a => a.Status == AppointmentStatus.Accepted);
            ViewBag.CompletedCount = all.Count(a => a.Status == AppointmentStatus.Completed);
            return View(list.ToList());
        }

        // One appointment: accept / decline, or write comment and prescription
        public IActionResult Details(int id)
        {
            var appointment = _store.GetDoctorAppointment(id, DoctorId);
            if (appointment == null) return NotFound();

            // Earlier visits of the same patient with this doctor
            ViewBag.PastVisits = _store.GetDoctorAppointments(DoctorId)
                .Where(a => a.PatientId == appointment.PatientId && a.AppointmentId != id)
                .OrderByDescending(a => a.AppointmentDate)
                .ToList();

            return View(appointment);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public IActionResult Accept(int id, bool fromDetails = false)
        {
            var appointment = _store.GetDoctorAppointment(id, DoctorId);
            if (appointment == null) return NotFound();

            if (appointment.Status != AppointmentStatus.Pending)
            {
                TempData["Error"] = "Only pending appointments can be accepted.";
            }
            else
            {
                _store.SetStatus(id, DoctorId, AppointmentStatus.Accepted);
                TempData["Success"] = $"Appointment with {appointment.Patient?.FullName} accepted.";
            }

            return fromDetails
                ? RedirectToAction(nameof(Details), new { id })
                : RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public IActionResult Decline(int id, string reason, bool fromDetails = false)
        {
            var appointment = _store.GetDoctorAppointment(id, DoctorId);
            if (appointment == null) return NotFound();

            if (appointment.Status != AppointmentStatus.Pending)
            {
                TempData["Error"] = "Only pending appointments can be declined.";
            }
            else if (reason != null && reason.Length > 500)
            {
                TempData["Error"] = "The reason is too long (500 characters maximum).";
                return RedirectToAction(nameof(Details), new { id });
            }
            else
            {
                _store.SetStatus(id, DoctorId, AppointmentStatus.Declined, reason);
                TempData["Success"] = $"Appointment with {appointment.Patient?.FullName} declined.";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public IActionResult Consult(int id, string doctorComment, string prescription, bool markCompleted = false)
        {
            var appointment = _store.GetDoctorAppointment(id, DoctorId);
            if (appointment == null) return NotFound();

            if (appointment.Status != AppointmentStatus.Accepted && appointment.Status != AppointmentStatus.Completed)
            {
                TempData["Error"] = "Accept the appointment first before adding a comment or prescription.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if ((doctorComment?.Length ?? 0) > 500 || (prescription?.Length ?? 0) > 500)
            {
                TempData["Error"] = "Comment and prescription must each be 500 characters or fewer.";
                return RedirectToAction(nameof(Details), new { id });
            }

            _store.SaveConsultation(id, DoctorId, doctorComment, prescription, markCompleted);
            TempData["Success"] = markCompleted
                ? "Saved and marked as completed."
                : "Comment and prescription saved.";
            return RedirectToAction(nameof(Details), new { id });
        }
    }
}
