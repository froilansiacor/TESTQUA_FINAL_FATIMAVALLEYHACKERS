using ClinicSystem.Data;
using ClinicSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ClinicSystem.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AppointmentsController : Controller
    {
        private readonly ClinicStore _store;

        public AppointmentsController(ClinicStore store)
        {
            _store = store;
        }

        // READ (list + filter by status)
        public IActionResult Index(string status)
        {
            ViewData["Status"] = status;
            return View(_store.GetAppointments(status));
        }

        // CREATE
        public IActionResult Create()
        {
            var appointment = new Appointment { AppointmentDate = DateTime.Today.AddDays(1).AddHours(9) };
            LoadDropdowns(appointment);
            return View(appointment);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public IActionResult Create(Appointment appointment)
        {
            ValidateSchedule(appointment, isNew: true);

            if (!ModelState.IsValid)
            {
                LoadDropdowns(appointment);
                return View(appointment);
            }

            _store.AddAppointment(appointment);
            TempData["Success"] = "Appointment booked successfully.";
            return RedirectToAction(nameof(Index));
        }

        // UPDATE
        public IActionResult Edit(int? id)
        {
            if (id == null) return NotFound();
            var appointment = _store.GetAppointment(id.Value);
            if (appointment == null) return NotFound();

            LoadDropdowns(appointment);
            return View(appointment);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public IActionResult Edit(int id, Appointment appointment)
        {
            if (id != appointment.AppointmentId) return NotFound();

            ValidateSchedule(appointment, isNew: false);

            if (!ModelState.IsValid)
            {
                LoadDropdowns(appointment);
                return View(appointment);
            }

            if (!_store.UpdateAppointment(appointment)) return NotFound();

            TempData["Success"] = "Appointment updated.";
            return RedirectToAction(nameof(Index));
        }

        // DELETE
        public IActionResult Delete(int? id)
        {
            if (id == null) return NotFound();
            var appointment = _store.GetAppointment(id.Value);
            if (appointment == null) return NotFound();
            return View(appointment);
        }

        [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
        public IActionResult DeleteConfirmed(int id)
        {
            _store.DeleteAppointment(id);
            TempData["Success"] = "Appointment deleted.";
            return RedirectToAction(nameof(Index));
        }

        // ---- helpers ----

        private void LoadDropdowns(Appointment a)
        {
            ViewBag.Patients = new SelectList(_store.GetPatients(), "PatientId", "FullName", a.PatientId);
            ViewBag.Doctors = new SelectList(_store.GetDoctors(), "DoctorId", "FullName", a.DoctorId);
            ViewBag.Statuses = new SelectList(AppointmentStatus.All, a.Status);
        }

        // Business rules: no past bookings, and no double-booking the same doctor at the same time
        private void ValidateSchedule(Appointment a, bool isNew)
        {
            if (isNew && a.AppointmentDate < DateTime.Now)
                ModelState.AddModelError(nameof(a.AppointmentDate), "Appointment must be in the future.");

            if (_store.HasConflict(a))
                ModelState.AddModelError(nameof(a.AppointmentDate), "This doctor already has an appointment at that time.");
        }
    }
}
