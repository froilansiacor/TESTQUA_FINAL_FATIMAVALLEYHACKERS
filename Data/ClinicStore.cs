using System.Security.Cryptography;
using System.Text;
using ClinicSystem.Models;

namespace ClinicSystem.Data
{
    /// <summary>
    /// In-memory data store used instead of a database.
    /// Registered as a singleton, so data lives until the app restarts.
    /// </summary>
    public class ClinicStore
    {
        private readonly object _lock = new();
        private readonly List<User> _users = new();
        private readonly List<Patient> _patients = new();
        private readonly List<Doctor> _doctors = new();
        private readonly List<Appointment> _appointments = new();
        private int _patientSeq;
        private int _appointmentSeq;

        public ClinicStore()
        {
            Seed();
        }

        // ---------- Users ----------

        public static string Hash(string input) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();

        // The role must match too, so a patient can't sign in through the admin form (and vice versa)
        public User ValidateUser(string username, string password, string role)
        {
            var hash = Hash(password);
            lock (_lock)
                return _users.FirstOrDefault(u =>
                    string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase) && u.PasswordHash == hash && u.Role == role);
        }

        // ---------- Patients ----------

        public List<Patient> GetPatients(string search = null)
        {
            lock (_lock)
            {
                IEnumerable<Patient> q = _patients;
                if (!string.IsNullOrWhiteSpace(search))
                {
                    q = q.Where(p =>
                        p.FirstName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                        p.LastName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                        p.Phone.Contains(search, StringComparison.OrdinalIgnoreCase));
                }
                return q.OrderBy(p => p.LastName).ThenBy(p => p.FirstName).ToList();
            }
        }

        public Patient GetPatient(int id)
        {
            lock (_lock)
            {
                var p = _patients.FirstOrDefault(x => x.PatientId == id);
                if (p == null) return null;
                p.Appointments = _appointments.Where(a => a.PatientId == id).Select(Hydrate).ToList();
                return p;
            }
        }

        public void AddPatient(Patient p)
        {
            lock (_lock)
            {
                p.PatientId = ++_patientSeq;
                _patients.Add(p);
            }
        }

        public bool UpdatePatient(Patient p)
        {
            lock (_lock)
            {
                var existing = _patients.FirstOrDefault(x => x.PatientId == p.PatientId);
                if (existing == null) return false;
                existing.FirstName = p.FirstName;
                existing.LastName = p.LastName;
                existing.DateOfBirth = p.DateOfBirth;
                existing.Gender = p.Gender;
                existing.Phone = p.Phone;
                existing.Email = p.Email;
                existing.Address = p.Address;
                return true;
            }
        }

        public bool PatientHasAppointments(int id)
        {
            lock (_lock) return _appointments.Any(a => a.PatientId == id);
        }

        public bool DeletePatient(int id)
        {
            lock (_lock) return _patients.RemoveAll(p => p.PatientId == id) > 0;
        }

        // ---------- Doctors ----------

        public List<Doctor> GetDoctors()
        {
            lock (_lock) return _doctors.OrderBy(d => d.FullName).ToList();
        }

        // ---------- Appointments ----------

        public List<Appointment> GetAppointments(string status = null)
        {
            lock (_lock)
            {
                IEnumerable<Appointment> q = _appointments;
                if (!string.IsNullOrEmpty(status)) q = q.Where(a => a.Status == status);
                return q.OrderByDescending(a => a.AppointmentDate).Select(Hydrate).ToList();
            }
        }

        public Appointment GetAppointment(int id)
        {
            lock (_lock)
            {
                var a = _appointments.FirstOrDefault(x => x.AppointmentId == id);
                return a == null ? null : Hydrate(a);
            }
        }

        public void AddAppointment(Appointment a)
        {
            lock (_lock)
            {
                a.AppointmentId = ++_appointmentSeq;
                _appointments.Add(a);
            }
        }

        public bool UpdateAppointment(Appointment a)
        {
            lock (_lock)
            {
                var existing = _appointments.FirstOrDefault(x => x.AppointmentId == a.AppointmentId);
                if (existing == null) return false;
                existing.PatientId = a.PatientId;
                existing.DoctorId = a.DoctorId;
                existing.AppointmentDate = a.AppointmentDate;
                existing.Reason = a.Reason;
                existing.Status = a.Status;
                existing.Notes = a.Notes;
                return true;
            }
        }

        public bool DeleteAppointment(int id)
        {
            lock (_lock) return _appointments.RemoveAll(a => a.AppointmentId == id) > 0;
        }

        // Same doctor, same time, not cancelled
        public bool HasConflict(Appointment a)
        {
            lock (_lock)
                return _appointments.Any(x =>
                    x.DoctorId == a.DoctorId &&
                    x.AppointmentDate == a.AppointmentDate &&
                    x.Status != AppointmentStatus.Cancelled &&
                    x.Status != AppointmentStatus.Declined &&
                    x.AppointmentId != a.AppointmentId);
        }

        // ---------- Registration and patient self-service ----------

        public bool UsernameExists(string username)
        {
            lock (_lock)
                return _users.Any(u => string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase));
        }

        // Creates the patient record and the login together
        public User RegisterPatient(RegisterViewModel m)
        {
            lock (_lock)
            {
                var patient = new Patient
                {
                    PatientId = ++_patientSeq,
                    FirstName = m.FirstName.Trim(),
                    LastName = m.LastName.Trim(),
                    DateOfBirth = m.DateOfBirth.Value.Date,
                    Gender = m.Gender,
                    Phone = m.Phone.Trim(),
                    Email = string.IsNullOrWhiteSpace(m.Email) ? null : m.Email.Trim(),
                    Address = string.IsNullOrWhiteSpace(m.Address) ? null : m.Address.Trim()
                };
                _patients.Add(patient);

                var user = new User
                {
                    UserId = _users.Max(u => u.UserId) + 1,
                    Username = m.Username.Trim(),
                    PasswordHash = Hash(m.Password),
                    FullName = patient.FullName,
                    Role = "Patient",
                    PatientId = patient.PatientId
                };
                _users.Add(user);
                return user;
            }
        }

        // A patient can only cancel their own Pending or Accepted appointment
        public bool CancelPatientAppointment(int id, int patientId)
        {
            lock (_lock)
            {
                var a = _appointments.FirstOrDefault(x => x.AppointmentId == id && x.PatientId == patientId);
                if (a == null) return false;
                if (a.Status != AppointmentStatus.Pending && a.Status != AppointmentStatus.Accepted) return false;
                a.Status = AppointmentStatus.Cancelled;
                return true;
            }
        }

        // ---------- Doctor portal ----------

        public Doctor GetDoctor(int id)
        {
            lock (_lock) return _doctors.FirstOrDefault(d => d.DoctorId == id);
        }

        public List<Appointment> GetDoctorAppointments(int doctorId)
        {
            lock (_lock)
                return _appointments.Where(a => a.DoctorId == doctorId).Select(Hydrate).ToList();
        }

        // Returns null when the appointment does not belong to this doctor
        public Appointment GetDoctorAppointment(int id, int doctorId)
        {
            lock (_lock)
            {
                var a = _appointments.FirstOrDefault(x => x.AppointmentId == id && x.DoctorId == doctorId);
                return a == null ? null : Hydrate(a);
            }
        }

        public bool SetStatus(int id, int doctorId, string status, string comment = null)
        {
            lock (_lock)
            {
                var a = _appointments.FirstOrDefault(x => x.AppointmentId == id && x.DoctorId == doctorId);
                if (a == null) return false;
                a.Status = status;
                if (!string.IsNullOrWhiteSpace(comment)) a.DoctorComment = comment.Trim();
                return true;
            }
        }

        public bool SaveConsultation(int id, int doctorId, string comment, string prescription, bool markCompleted)
        {
            lock (_lock)
            {
                var a = _appointments.FirstOrDefault(x => x.AppointmentId == id && x.DoctorId == doctorId);
                if (a == null) return false;
                a.DoctorComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
                a.Prescription = string.IsNullOrWhiteSpace(prescription) ? null : prescription.Trim();
                if (markCompleted) a.Status = AppointmentStatus.Completed;
                return true;
            }
        }

        // ---------- Dashboard counters ----------

        public int PatientCount { get { lock (_lock) return _patients.Count; } }
        public int DoctorCount { get { lock (_lock) return _doctors.Count; } }
        public int TodayCount { get { lock (_lock) return _appointments.Count(a => a.AppointmentDate.Date == DateTime.Today); } }
        public int PendingCount { get { lock (_lock) return _appointments.Count(a => a.Status == AppointmentStatus.Pending); } }

        // ---------- helpers ----------

        private Appointment Hydrate(Appointment a)
        {
            a.Patient = _patients.FirstOrDefault(p => p.PatientId == a.PatientId);
            a.Doctor = _doctors.FirstOrDefault(d => d.DoctorId == a.DoctorId);
            return a;
        }

        private void Seed()
        {
            // login: admin / admin123
            _users.Add(new User
            {
                UserId = 1,
                Username = "admin",
                PasswordHash = Hash("admin123"),
                FullName = "Clinic Administrator",
                Role = "Admin"
            });

            // patient logins (password: patient123), linked to patient records 1 and 2
            _users.Add(new User { UserId = 2, Username = "juan",  PasswordHash = Hash("patient123"), FullName = "Juan Dela Cruz", Role = "Patient", PatientId = 1 });
            _users.Add(new User { UserId = 3, Username = "maria", PasswordHash = Hash("patient123"), FullName = "Maria Garcia",   Role = "Patient", PatientId = 2 });

            // doctor logins (password: doctor123), linked to doctor records 1-5
            _users.Add(new User { UserId = 4, Username = "drsantos",     PasswordHash = Hash("doctor123"), FullName = "Dr. Maria Santos",   Role = "Doctor", DoctorId = 1 });
            _users.Add(new User { UserId = 5, Username = "drreyes",      PasswordHash = Hash("doctor123"), FullName = "Dr. Jose Reyes",     Role = "Doctor", DoctorId = 2 });
            _users.Add(new User { UserId = 6, Username = "drvillanueva", PasswordHash = Hash("doctor123"), FullName = "Dr. Ana Villanueva", Role = "Doctor", DoctorId = 3 });
            _users.Add(new User { UserId = 7, Username = "drmendoza",    PasswordHash = Hash("doctor123"), FullName = "Dr. Carlo Mendoza",  Role = "Doctor", DoctorId = 4 });
            _users.Add(new User { UserId = 8, Username = "drfernandez",  PasswordHash = Hash("doctor123"), FullName = "Dr. Liza Fernandez", Role = "Doctor", DoctorId = 5 });

            _doctors.AddRange(new[]
            {
                new Doctor { DoctorId = 1, FullName = "Dr. Maria Santos",   Specialty = "General Medicine", Phone = "0917-111-2233", Email = "maria.santos@carelink.ph" },
                new Doctor { DoctorId = 2, FullName = "Dr. Jose Reyes",     Specialty = "Pediatrics",       Phone = "0918-222-3344", Email = "jose.reyes@carelink.ph" },
                new Doctor { DoctorId = 3, FullName = "Dr. Ana Villanueva", Specialty = "Dermatology",      Phone = "0919-333-4455", Email = "ana.villanueva@carelink.ph" },
                new Doctor { DoctorId = 4, FullName = "Dr. Carlo Mendoza",  Specialty = "Cardiology",       Phone = "0920-444-5566", Email = "carlo.mendoza@carelink.ph" },
                new Doctor { DoctorId = 5, FullName = "Dr. Liza Fernandez", Specialty = "Dentistry",        Phone = "0921-555-6677", Email = "liza.fernandez@carelink.ph" },
            });

            AddPatient(new Patient { FirstName = "Juan",     LastName = "Dela Cruz", DateOfBirth = new DateTime(1990, 3, 15),  Gender = "Male",   Phone = "0905-123-4567", Email = "juan.delacruz@email.com",  Address = "Poblacion, Santa Fe, Cebu" });
            AddPatient(new Patient { FirstName = "Maria",    LastName = "Garcia",    DateOfBirth = new DateTime(1985, 7, 22),  Gender = "Female", Phone = "0906-234-5678", Email = "maria.garcia@email.com",   Address = "Kinatarkan, Santa Fe, Cebu" });
            AddPatient(new Patient { FirstName = "Pedro",    LastName = "Ramos",     DateOfBirth = new DateTime(2015, 11, 2),  Gender = "Male",   Phone = "0907-345-6789", Email = "",                         Address = "Hagdan, Santa Fe, Cebu" });
            AddPatient(new Patient { FirstName = "Sofia",    LastName = "Lim",       DateOfBirth = new DateTime(1978, 1, 30),  Gender = "Female", Phone = "0908-456-7890", Email = "sofia.lim@email.com",      Address = "Talisay, Santa Fe, Cebu" });
            AddPatient(new Patient { FirstName = "Miguel",   LastName = "Torres",    DateOfBirth = new DateTime(2001, 9, 9),   Gender = "Male",   Phone = "0909-567-8901", Email = "miguel.torres@email.com",  Address = "Maricaban, Santa Fe, Cebu" });
            AddPatient(new Patient { FirstName = "Angelica", LastName = "Cruz",      DateOfBirth = new DateTime(1995, 5, 18),  Gender = "Female", Phone = "0910-678-9012", Email = "angelica.cruz@email.com",  Address = "Langub, Santa Fe, Cebu" });

            // Dates are relative to today so Pending / Accepted ones are always upcoming
            var d = DateTime.Today;
            AddAppointment(new Appointment { PatientId = 1, DoctorId = 1, AppointmentDate = d.AddDays(-5).AddHours(9),    Reason = "Annual check-up",         Status = AppointmentStatus.Completed, Notes = "Blood pressure normal.",
                DoctorComment = "Vital signs are normal. Keep a balanced diet and exercise 3 times a week.", Prescription = "Vitamin C 500 mg, once daily for 30 days." });
            AddAppointment(new Appointment { PatientId = 2, DoctorId = 3, AppointmentDate = d.AddDays(-4).AddHours(10.5), Reason = "Skin rash consultation",  Status = AppointmentStatus.Completed, Notes = "Prescribed topical cream.",
                DoctorComment = "Mild contact dermatitis. Avoid scented soaps.", Prescription = "Hydrocortisone 1% cream, apply twice daily for 7 days." });
            AddAppointment(new Appointment { PatientId = 3, DoctorId = 2, AppointmentDate = d.AddDays(-3).AddHours(14),   Reason = "Fever and cough",         Status = AppointmentStatus.Cancelled, Notes = "Patient did not show up." });
            AddAppointment(new Appointment { PatientId = 4, DoctorId = 4, AppointmentDate = d.AddDays(1).AddHours(9.5),   Reason = "Chest pain follow-up",    Status = AppointmentStatus.Pending });
            AddAppointment(new Appointment { PatientId = 5, DoctorId = 5, AppointmentDate = d.AddDays(1).AddHours(11),    Reason = "Teeth cleaning",          Status = AppointmentStatus.Accepted });
            AddAppointment(new Appointment { PatientId = 6, DoctorId = 1, AppointmentDate = d.AddDays(2).AddHours(8.5),   Reason = "Headache and dizziness",  Status = AppointmentStatus.Pending });
            AddAppointment(new Appointment { PatientId = 1, DoctorId = 3, AppointmentDate = d.AddDays(5).AddHours(15),    Reason = "Acne treatment",          Status = AppointmentStatus.Pending });
            AddAppointment(new Appointment { PatientId = 2, DoctorId = 1, AppointmentDate = d.AddDays(1).AddHours(14),    Reason = "Lab results review",      Status = AppointmentStatus.Accepted });
            AddAppointment(new Appointment { PatientId = 3, DoctorId = 1, AppointmentDate = d.AddDays(3).AddHours(10),    Reason = "Persistent cough",        Status = AppointmentStatus.Pending });
        }
    }
}
