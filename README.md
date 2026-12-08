<<<<<<< HEAD
# TESTQUA_FINAL_FATIMAVALLEYHACKERS
=======
# Clinic Appointment and Patient Management System

ASP.NET Core MVC + Bootstrap 5. **No database**: data is kept in an in-memory store
(`Data/ClinicStore.cs`) seeded with sample records. Changes reset when the app restarts.

## Run
```
dotnet run --urls http://localhost:5080
```
The browser opens automatically. If your PC has a different .NET version, change `<TargetFramework>` in `ClinicSystem.csproj`.

## Logins
Home page -> **Login** -> choose **Patient**, **Doctor** or **Admin**.

| Type | Username | Password | Can access |
|---|---|---|---|
| Admin | `admin` | `admin123` | Dashboard, Patients, Appointments, Doctors |
| Doctor | `drsantos` | `doctor123` | Own appointments: accept / decline, comment, prescription |
| Doctor | `drreyes`, `drvillanueva`, `drmendoza`, `drfernandez` | `doctor123` | Same, for their own patients |
| Patient | `juan` / `maria` | `patient123` | Own appointments, doctor's comments and prescriptions |

Each login only works through its own form, and each role is blocked from the other roles' pages.

## Appointment flow
1. Admin books an appointment -> status **Pending** (patient booking is a TODO).
2. The doctor opens **My Appointments** and **Accepts** or **Declines** it (optional reason).
3. After accepting, the doctor adds a **comment** and **prescription**, and can mark it **Completed**.
4. The patient sees the status, comment and prescription under **My Appointments**.

Statuses: Pending, Accepted, Declined, Completed, Cancelled.

## Status (partial)
| Module | Status |
|---|---|
| Landing page, 3-way login (Patient / Doctor / Admin), role-based access | Done |
| Patients CRUD + search (admin) | Done |
| Appointments CRUD + status filter + double-booking check (admin) | Done |
| Doctor portal: pending queue, accept / decline, comment + prescription | Done |
| Patient portal: view own details, appointments, comments, prescriptions | Done |
| About / Contact | Done (fill in your details) |
| Doctors management (admin) | List only - Create / Edit / Delete TODO |
| Patient portal: book / cancel appointment | TODO |

## Structure
- `Models/` - entities with validation attributes
- `Data/ClinicStore.cs` - in-memory store (replaces the database)
- `Controllers/` - Home, Account, Patients, Appointments, Doctors, DoctorPortal, Portal
- `Views/` - Razor views with Bootstrap


## Patient registration and booking

- **Register**: the landing page, navbar and login pages have a Register button. A new patient fills in
  personal details and a username/password and is signed in straight away.
- **Book an appointment**: Patient portal > Book Appointment. Choose a doctor (cards show specialty),
  pick a date/time and give a reason. The request is saved as **Pending** and the doctor sees it in the Doctor portal.
- **Cancel**: patients can cancel their own Pending or Accepted upcoming appointments.
- Double-booking the same doctor at the same time is blocked.
- Data is in memory, so registrations reset when the app restarts.
>>>>>>> d5f264035e71d241d00e89c15e0513470f68e22e
