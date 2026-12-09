using Microsoft.Playwright;
using System.Text.RegularExpressions;

// ============================================================
// CLINIC SYSTEM - PLAYWRIGHT TEST SUITE
// MEMBER 4: TC-A01 .. TC-D06  (51 tests)
//
// Before running:
//   1. Restart the ClinicSystem app so the in-memory data is fresh.
//   2. Keep it running, then run:  dotnet run
//      (or  dotnet run -- http://localhost:5080  to use another address)
//
// The script signs in once at the start as SETUP.
// There are no login / sign-up / register test cases.
// ============================================================

string baseUrl = args.Length > 0 ? args[0].TrimEnd('/') : "http://localhost:5080";
bool pauseBetweenModules = true;

const string AdminUser = "admin";
const string AdminPass = "admin123";
const string DoctorUser = "drsantos";
const string DoctorPass = "doctor123";

using var playwright = await Playwright.CreateAsync();
await using var browser = await playwright.Chromium.LaunchAsync(
    new BrowserTypeLaunchOptions
    {
        Headless = false,
        Channel = "chrome",
        SlowMo = 150
    }
);

var adminCtx = await browser.NewContextAsync(new BrowserNewContextOptions { IgnoreHTTPSErrors = true });
var doctorCtx = await browser.NewContextAsync(new BrowserNewContextOptions { IgnoreHTTPSErrors = true });
var admin = await adminCtx.NewPageAsync();
var doctor = await doctorCtx.NewPageAsync();
admin.SetDefaultTimeout(8000);
doctor.SetDefaultTimeout(8000);

// The doctor "Decline" button asks "Decline this appointment?" - accept it
doctor.Dialog += async (_, d) => await d.AcceptAsync();

var results = new List<(string Id, bool Pass)>();

// ---------- helpers ----------
string N(string? s) => Regex.Replace(s ?? "", @"\s+", " ").Trim();

async Task<string> Txt(ILocator l) => N(await l.First.TextContentAsync());

async Task<string> Alert(IPage p) => await Txt(p.Locator(".alert"));

async Task<string> Errors(IPage p)
{
    await p.WaitForLoadStateAsync(LoadState.DOMContentLoaded);
    await p.WaitForTimeoutAsync(400);
    var all = await p.Locator(".text-danger").AllTextContentsAsync();
    return string.Join(" | ", all.Select(N).Where(t => t != ""));
}

ILocator Row(IPage p, string text) =>
    p.Locator("table tbody tr", new PageLocatorOptions { HasText = text });

async Task Save(IPage p) => await p.Locator("main button[type='submit']").ClickAsync();

async Task<string> Cell(IPage p, string rowText, int index) =>
    await Txt(Row(p, rowText).Locator("td").Nth(index));

async Task Tc(string id, string title, Func<Task<(string Expected, string Actual)>> body)
{
    string expected, actual;
    try
    {
        (expected, actual) = await body();
    }
    catch (Exception ex)
    {
        expected = "no exception";
        actual = $"{ex.GetType().Name}: {ex.Message.Split('\n')[0]}";
    }

    bool pass = expected == actual;
    results.Add((id, pass));
    Console.WriteLine($"{id} - {title}");
    Console.WriteLine($"Expected: {expected}");
    Console.WriteLine($"Actual:   {actual}");
    Console.WriteLine($"Result:   {(pass ? "PASS" : "FAIL")}");
    Console.WriteLine();
}

void Module(string name)
{
    Console.WriteLine("==================================================");
    Console.WriteLine($"MODULE: {name}");
    Console.WriteLine("==================================================");
}

void PauseIfNeeded(string next)
{
    if (!pauseBetweenModules) return;
    Console.WriteLine($"Press Enter to proceed to {next}.");
    Console.ReadLine();
}

// ---------- unique test data ----------
string run = DateTime.Now.ToString("HHmmss");
int seq = 0;
string U(string prefix) => $"{prefix}{run}x{++seq}";

var slotBase = DateTime.Today.AddDays(30 + Random.Shared.Next(1, 3000)).AddHours(8);
int slot = 0;
DateTime NextSlot() => slotBase.AddMinutes(30 * slot++);
string Dt(DateTime d) => d.ToString("yyyy-MM-ddTHH:mm");

// ---------- setup: sign in once (not a test case) ----------
async Task LoginAs(IPage p, string role, string user, string pass)
{
    await p.GotoAsync($"{baseUrl}/Account/SignIn?role={role}");
    await p.Locator("#Username").FillAsync(user);
    await p.Locator("#Password").FillAsync(pass);
    await p.Locator("main button[type='submit']").ClickAsync();
    await p.Locator("button:has-text('Logout')").WaitForAsync();
}

try
{
    await LoginAs(admin, "Admin", AdminUser, AdminPass);
    await LoginAs(doctor, "Doctor", DoctorUser, DoctorPass);
}
catch (Exception ex)
{
    Console.WriteLine("SETUP FAILED. Is the ClinicSystem app running at " + baseUrl + " ?");
    Console.WriteLine(ex.Message);
    return;
}

// ---------- page helpers (patients) ----------
async Task FillPatientForm(string first, string last, string phone, string email, string dob = "1992-04-10")
{
    await admin.Locator("#FirstName").FillAsync(first);
    await admin.Locator("#LastName").FillAsync(last);
    await admin.Locator("#DateOfBirth").FillAsync(dob);
    await admin.Locator("#Gender").SelectOptionAsync("Male");
    await admin.Locator("#Phone").FillAsync(phone);
    await admin.Locator("#Email").FillAsync(email);
    await admin.Locator("#Address").FillAsync("Test Address, Cebu");
}

async Task<string> AddPatient(string first, string last, string phone = "0912-345-6789")
{
    await admin.GotoAsync(baseUrl + "/Patients/Create");
    await FillPatientForm(first, last, phone, last.ToLower() + "@mail.com");
    await Save(admin);
    return await Alert(admin);
}

async Task SearchPatients(string term)
{
    await admin.GotoAsync(baseUrl + "/Patients");
    await admin.Locator("input[name='search']").FillAsync(term);
    await admin.Locator("button:has-text('Search')").ClickAsync();
    await admin.WaitForURLAsync("**search=**");
}

// ---------- page helpers (appointments) ----------
async Task FillAppointment(string patient, string doctorName, string reason, string status, DateTime when)
{
    await admin.GotoAsync(baseUrl + "/Appointments/Create");
    await admin.Locator("#PatientId").SelectOptionAsync(new SelectOptionValue { Label = patient });
    await admin.Locator("#DoctorId").SelectOptionAsync(new SelectOptionValue { Label = doctorName });
    await admin.Locator("#AppointmentDate").FillAsync(Dt(when));
    await admin.Locator("#Status").SelectOptionAsync(new SelectOptionValue { Label = status });
    await admin.Locator("#Reason").FillAsync(reason);
    await Save(admin);
}

// Books an appointment through the admin form and returns its (unique) reason
async Task<string> NewAppt(string patient, string doctorName, string status, string tag, DateTime? when = null)
{
    string reason = U(tag);
    await FillAppointment(patient, doctorName, reason, status, when ?? NextSlot());
    await Alert(admin);
    return reason;
}

async Task<string> BadgeOf(string reason)
{
    await admin.GotoAsync(baseUrl + "/Appointments");
    return await Txt(Row(admin, reason).Locator(".badge"));
}

// ---------- page helpers (doctor portal) ----------
async Task OpenDoctorAppt(string tab, string reason)
{
    await doctor.GotoAsync($"{baseUrl}/DoctorPortal?tab={tab}");
    await Row(doctor, reason).Locator("a.btn-outline-primary").ClickAsync();
}

// ============================================================
// MODULE A: PATIENT MANAGEMENT  (add, update, view, delete, search)
// ============================================================
Module("A. Patient Management");

await Tc("TC-A01", "Patients page shows the 'Patients' heading", async () =>
{
    await admin.GotoAsync(baseUrl + "/Patients");
    return ("Patients", await Txt(admin.Locator("main h2")));
});

await Tc("TC-A02", "Patient list shows at least the 6 seeded patients", async () =>
{
    await admin.GotoAsync(baseUrl + "/Patients");
    int count = await admin.Locator("table tbody tr").CountAsync();
    return ("True", (count >= 6).ToString());
});

await Tc("TC-A03", "Patient table has the expected column headers", async () =>
{
    await admin.GotoAsync(baseUrl + "/Patients");
    var heads = (await admin.Locator("table thead th").AllTextContentsAsync()).Select(N);
    return ("Name|Date of Birth|Gender|Phone|Email|Actions", string.Join("|", heads));
});

await Tc("TC-A04", "Search by last name finds only that patient", async () =>
{
    await SearchPatients("Ramos");
    int rows = await admin.Locator("table tbody tr").CountAsync();
    string name = await Txt(admin.Locator("table tbody tr td").First);
    return ("1|Pedro Ramos", $"{rows}|{name}");
});

await Tc("TC-A05", "Search by phone number finds the matching patient", async () =>
{
    await SearchPatients("0909-567-8901");
    return ("Miguel Torres", await Txt(admin.Locator("table tbody tr td").First));
});

await Tc("TC-A06", "Search with no match shows 'No patients found.'", async () =>
{
    await SearchPatients("zzzzqqqq");
    return ("No patients found.", await Txt(admin.Locator("table tbody td[colspan]")));
});

await Tc("TC-A07", "Empty add-patient form shows required-field errors", async () =>
{
    await admin.GotoAsync(baseUrl + "/Patients/Create");
    await Save(admin);
    string errors = await Errors(admin);
    bool ok = errors.Contains("First name is required.") && errors.Contains("Last name is required.")
              && errors.Contains("Phone number is required.");
    return ("True", ok.ToString());
});

await Tc("TC-A08", "Invalid phone number is rejected", async () =>
{
    await admin.GotoAsync(baseUrl + "/Patients/Create");
    await FillPatientForm(U("Val"), U("Phone"), "abc", "ok@mail.com");
    await Save(admin);
    return ("True", (await Errors(admin)).Contains("Enter a valid phone number.").ToString());
});

await Tc("TC-A09", "Invalid email address is rejected", async () =>
{
    await admin.GotoAsync(baseUrl + "/Patients/Create");
    await FillPatientForm(U("Val"), U("Mail"), "0912-345-6789", "not-an-email");
    await Save(admin);
    return ("True", (await Errors(admin)).Contains("Enter a valid email address.").ToString());
});

await Tc("TC-A10", "Date of birth in the future is rejected", async () =>
{
    await admin.GotoAsync(baseUrl + "/Patients/Create");
    await FillPatientForm(U("Val"), U("Dob"), "0912-345-6789", "dob@mail.com", "2999-12-31");
    await Save(admin);
    return ("True", (await Errors(admin)).Contains("Date of birth cannot be in the future.").ToString());
});

await Tc("TC-A11", "A new patient can be added and appears in the list", async () =>
{
    string last = U("Added");
    string alert = await AddPatient("Test", last);
    await admin.GotoAsync(baseUrl + "/Patients");
    int rows = await Row(admin, last).CountAsync();
    return ("Patient added successfully.|1", $"{alert}|{rows}");
});

await Tc("TC-A12", "View shows the patient's details page", async () =>
{
    await admin.GotoAsync(baseUrl + "/Patients");
    await Row(admin, "Pedro Ramos").Locator("a:has-text('View')").ClickAsync();
    string heading = await Txt(admin.Locator("main h2"));
    string body = await Txt(admin.Locator("main dl"));
    return ("Pedro Ramos|True", $"{heading}|{body.Contains("Hagdan, Santa Fe, Cebu")}");
});

await Tc("TC-A13", "A patient's phone number can be edited", async () =>
{
    string last = U("Edit");
    await AddPatient("Test", last);
    await admin.GotoAsync(baseUrl + "/Patients");
    await Row(admin, last).Locator("a:has-text('Edit')").ClickAsync();
    await admin.Locator("#Phone").FillAsync("0999-888-7777");
    await Save(admin);
    string alert = await Alert(admin);
    string phone = await Cell(admin, last, 3);
    return ("Patient updated successfully.|0999-888-7777", $"{alert}|{phone}");
});

await Tc("TC-A14", "A patient with no appointments can be deleted", async () =>
{
    string last = U("Del");
    await AddPatient("Test", last);
    await admin.GotoAsync(baseUrl + "/Patients");
    await Row(admin, last).Locator("a:has-text('Delete')").ClickAsync();
    await Save(admin);
    string alert = await Alert(admin);
    int rows = await Row(admin, last).CountAsync();
    return ("Patient deleted.|0", $"{alert}|{rows}");
});

await Tc("TC-A15", "A patient who has appointments cannot be deleted", async () =>
{
    await admin.GotoAsync(baseUrl + "/Patients");
    await Row(admin, "Juan Dela Cruz").Locator("a:has-text('Delete')").ClickAsync();
    await Save(admin);
    return ("Cannot delete this patient because they still have appointments.", await Alert(admin));
});

PauseIfNeeded("Module B (Doctor Management)");

// ============================================================
// MODULE B: DOCTOR MANAGEMENT  (profiles + specializations)
// NOTE: the app currently only lists doctors (Create/Edit/Delete are TODO),
// so these tests cover the doctor profiles and specializations that exist.
// ============================================================
Module("B. Doctor Management");

await Tc("TC-B01", "Doctors page shows the 'Doctors' heading", async () =>
{
    await admin.GotoAsync(baseUrl + "/Doctors");
    return ("Doctors", await Txt(admin.Locator("main h2")));
});

await Tc("TC-B02", "Doctor table has the expected column headers", async () =>
{
    await admin.GotoAsync(baseUrl + "/Doctors");
    var heads = (await admin.Locator("table thead th").AllTextContentsAsync()).Select(N);
    return ("Name|Specialty|Phone|Email", string.Join("|", heads));
});

await Tc("TC-B03", "Five doctors are listed", async () =>
{
    await admin.GotoAsync(baseUrl + "/Doctors");
    return ("5", (await admin.Locator("table tbody tr").CountAsync()).ToString());
});

await Tc("TC-B04", "Doctors are listed alphabetically by name", async () =>
{
    await admin.GotoAsync(baseUrl + "/Doctors");
    var names = (await admin.Locator("table tbody tr td:first-child").AllTextContentsAsync()).Select(N);
    return ("Dr. Ana Villanueva|Dr. Carlo Mendoza|Dr. Jose Reyes|Dr. Liza Fernandez|Dr. Maria Santos",
        string.Join("|", names));
});

await Tc("TC-B05", "Dr. Maria Santos - General Medicine", async () =>
{
    await admin.GotoAsync(baseUrl + "/Doctors");
    return ("General Medicine", await Cell(admin, "Maria Santos", 1));
});

await Tc("TC-B06", "Dr. Jose Reyes - Pediatrics", async () =>
{
    await admin.GotoAsync(baseUrl + "/Doctors");
    return ("Pediatrics", await Cell(admin, "Jose Reyes", 1));
});

await Tc("TC-B07", "Dr. Ana Villanueva - Dermatology", async () =>
{
    await admin.GotoAsync(baseUrl + "/Doctors");
    return ("Dermatology", await Cell(admin, "Ana Villanueva", 1));
});

await Tc("TC-B08", "Dr. Carlo Mendoza - Cardiology", async () =>
{
    await admin.GotoAsync(baseUrl + "/Doctors");
    return ("Cardiology", await Cell(admin, "Carlo Mendoza", 1));
});

await Tc("TC-B09", "Dr. Liza Fernandez - Dentistry", async () =>
{
    await admin.GotoAsync(baseUrl + "/Doctors");
    return ("Dentistry", await Cell(admin, "Liza Fernandez", 1));
});

await Tc("TC-B10", "Dr. Maria Santos phone number", async () =>
{
    await admin.GotoAsync(baseUrl + "/Doctors");
    return ("0917-111-2233", await Cell(admin, "Maria Santos", 2));
});

await Tc("TC-B11", "Dr. Jose Reyes email address", async () =>
{
    await admin.GotoAsync(baseUrl + "/Doctors");
    return ("jose.reyes@carelink.ph", await Cell(admin, "Jose Reyes", 3));
});

await Tc("TC-B12", "Every doctor has a different specialty", async () =>
{
    await admin.GotoAsync(baseUrl + "/Doctors");
    var specs = (await admin.Locator("table tbody tr td:nth-child(2)").AllTextContentsAsync()).Select(N).ToList();
    return ("5", specs.Distinct().Count().ToString());
});

await Tc("TC-B13", "Doctor dropdown on the booking form has 5 doctors", async () =>
{
    await admin.GotoAsync(baseUrl + "/Appointments/Create");
    int options = await admin.Locator("#DoctorId option").CountAsync();
    return ("6", options.ToString());   // 5 doctors + the '-- Select doctor --' placeholder
});

await Tc("TC-B14", "'Doctors' navigation link opens the doctors page", async () =>
{
    await admin.GotoAsync(baseUrl);
    await admin.Locator("a.nav-link:has-text('Doctors')").ClickAsync();
    await admin.WaitForURLAsync("**/Doctors");
    return ("Doctors", await Txt(admin.Locator("main h2")));
});

await Tc("TC-B15", "A doctor account cannot open the admin Doctors page", async () =>
{
    await doctor.GotoAsync(baseUrl + "/Doctors");
    return ("True", doctor.Url.Contains("AccessDenied").ToString());
});

PauseIfNeeded("Module C (Appointment Management)");

// ============================================================
// MODULE C: APPOINTMENT MANAGEMENT  (book, edit, delete, validation)
// ============================================================
Module("C. Appointment Management");

await Tc("TC-C01", "Appointments page shows the 'Appointments' heading", async () =>
{
    await admin.GotoAsync(baseUrl + "/Appointments");
    return ("Appointments", await Txt(admin.Locator("main h2")));
});

await Tc("TC-C02", "Appointment table has the expected column headers", async () =>
{
    await admin.GotoAsync(baseUrl + "/Appointments");
    var heads = (await admin.Locator("table thead th").AllTextContentsAsync()).Select(N);
    return ("Date & Time|Patient|Doctor|Reason|Status|Actions", string.Join("|", heads));
});

await Tc("TC-C03", "Seeded 'Annual check-up' belongs to Juan Dela Cruz", async () =>
{
    await admin.GotoAsync(baseUrl + "/Appointments");
    return ("Juan Dela Cruz", await Cell(admin, "Annual check-up", 1));
});

await Tc("TC-C04", "An appointment can be booked and appears in the list", async () =>
{
    string reason = U("Book");
    await FillAppointment("Pedro Ramos", "Dr. Maria Santos", reason, "Pending", NextSlot());
    string alert = await Alert(admin);
    await admin.GotoAsync(baseUrl + "/Appointments");
    int rows = await Row(admin, reason).CountAsync();
    return ("Appointment booked successfully.|1", $"{alert}|{rows}");
});

await Tc("TC-C05", "Empty booking form shows required-field errors", async () =>
{
    await admin.GotoAsync(baseUrl + "/Appointments/Create");
    await Save(admin);
    string errors = await Errors(admin);
    bool ok = errors.Contains("Please select a patient.") && errors.Contains("Please select a doctor.")
              && errors.Contains("Reason for visit is required.");
    return ("True", ok.ToString());
});

await Tc("TC-C06", "Booking in the past is rejected", async () =>
{
    await FillAppointment("Pedro Ramos", "Dr. Maria Santos", U("Past"), "Pending", DateTime.Today.AddDays(-1).AddHours(9));
    return ("True", (await Errors(admin)).Contains("Appointment must be in the future.").ToString());
});

await Tc("TC-C07", "Double-booking the same doctor and time is blocked", async () =>
{
    var when = NextSlot();
    await NewAppt("Pedro Ramos", "Dr. Maria Santos", "Pending", "First", when);
    await FillAppointment("Sofia Lim", "Dr. Maria Santos", U("Second"), "Pending", when);
    return ("True", (await Errors(admin)).Contains("This doctor already has an appointment at that time.").ToString());
});

await Tc("TC-C08", "Same time with a different doctor is allowed", async () =>
{
    var when = NextSlot();
    await NewAppt("Pedro Ramos", "Dr. Maria Santos", "Pending", "SameA", when);
    string reason = U("SameB");
    await FillAppointment("Sofia Lim", "Dr. Jose Reyes", reason, "Pending", when);
    return ("Appointment booked successfully.", await Alert(admin));
});

await Tc("TC-C09", "Appointment reason can be edited", async () =>
{
    string reason = await NewAppt("Pedro Ramos", "Dr. Maria Santos", "Pending", "EditR");
    string newReason = U("Edited");
    await admin.GotoAsync(baseUrl + "/Appointments");
    await Row(admin, reason).Locator("a:has-text('Edit')").ClickAsync();
    await admin.Locator("#Reason").FillAsync(newReason);
    await Save(admin);
    string alert = await Alert(admin);
    int rows = await Row(admin, newReason).CountAsync();
    return ("Appointment updated.|1", $"{alert}|{rows}");
});

await Tc("TC-C10", "Appointment status can be changed to Accepted", async () =>
{
    string reason = await NewAppt("Pedro Ramos", "Dr. Maria Santos", "Pending", "EditS");
    await admin.GotoAsync(baseUrl + "/Appointments");
    await Row(admin, reason).Locator("a:has-text('Edit')").ClickAsync();
    await admin.Locator("#Status").SelectOptionAsync(new SelectOptionValue { Label = "Accepted" });
    await Save(admin);
    await Alert(admin);
    return ("Accepted", await BadgeOf(reason));
});

await Tc("TC-C11", "An appointment can be deleted", async () =>
{
    string reason = await NewAppt("Pedro Ramos", "Dr. Maria Santos", "Pending", "Del");
    await admin.GotoAsync(baseUrl + "/Appointments");
    await Row(admin, reason).Locator("a:has-text('Delete')").ClickAsync();
    await Save(admin);
    string alert = await Alert(admin);
    int rows = await Row(admin, reason).CountAsync();
    return ("Appointment deleted.|0", $"{alert}|{rows}");
});

await Tc("TC-C12", "Delete page shows the appointment and Cancel goes back", async () =>
{
    string reason = await NewAppt("Pedro Ramos", "Dr. Maria Santos", "Pending", "DelPage");
    await admin.GotoAsync(baseUrl + "/Appointments");
    await Row(admin, reason).Locator("a:has-text('Delete')").ClickAsync();
    bool showsReason = (await Txt(admin.Locator("main dl"))).Contains(reason);
    await admin.Locator("main a:has-text('Cancel')").ClickAsync();
    await admin.WaitForURLAsync("**/Appointments");
    int rows = await Row(admin, reason).CountAsync();
    return ("True|1", $"{showsReason}|{rows}");
});

await Tc("TC-C13", "Cancel on the booking form returns to the list", async () =>
{
    await admin.GotoAsync(baseUrl + "/Appointments/Create");
    await admin.Locator("main a:has-text('Cancel')").ClickAsync();
    await admin.WaitForURLAsync("**/Appointments");
    return ("Appointments", await Txt(admin.Locator("main h2")));
});

await Tc("TC-C14", "Status dropdown lists all five statuses", async () =>
{
    await admin.GotoAsync(baseUrl + "/Appointments/Create");
    var opts = (await admin.Locator("#Status option").AllTextContentsAsync()).Select(N);
    return ("Pending,Accepted,Declined,Completed,Cancelled", string.Join(",", opts));
});

await Tc("TC-C15", "Patient dropdown lists the patients", async () =>
{
    await admin.GotoAsync(baseUrl + "/Appointments/Create");
    int options = await admin.Locator("#PatientId option").CountAsync();
    return ("True", (options >= 7).ToString());   // 6 seeded patients + placeholder
});

PauseIfNeeded("Module D (Consultation Records)");

// ============================================================
// MODULE D: CONSULTATION RECORDS  (doctor comment + prescription)
// Signed in as Dr. Maria Santos
// ============================================================
Module("D. Consultation Records");

async Task<string> AcceptedForSantos(string patient = "Pedro Ramos") =>
    await NewAppt(patient, "Dr. Maria Santos", "Accepted", "Consult");

await Tc("TC-D01", "Doctor dashboard welcomes Dr. Maria Santos", async () =>
{
    await doctor.GotoAsync(baseUrl + "/DoctorPortal");
    return ("Welcome, Dr. Maria Santos", await Txt(doctor.Locator("main h2")));
});

await Tc("TC-D02", "Doctor dashboard shows the specialty", async () =>
{
    await doctor.GotoAsync(baseUrl + "/DoctorPortal");
    return ("General Medicine", await Txt(doctor.Locator("div.mb-4 > p.mb-0")));
});

await Tc("TC-D03", "Completed visit shows the saved doctor's comment", async () =>
{
    await OpenDoctorAppt("History", "Annual check-up");
    return ("Vital signs are normal. Keep a balanced diet and exercise 3 times a week.",
        N(await doctor.Locator("#doctorComment").InputValueAsync()));
});

await Tc("TC-D04", "Completed visit shows the saved prescription", async () =>
{
    await OpenDoctorAppt("History", "Annual check-up");
    return ("Vitamin C 500 mg, once daily for 30 days.",
        N(await doctor.Locator("#prescription").InputValueAsync()));
});

await Tc("TC-D05", "Completed row has the 'Comment / Rx' button", async () =>
{
    await doctor.GotoAsync(baseUrl + "/DoctorPortal?tab=History");
    return ("Comment / Rx", await Txt(Row(doctor, "Annual check-up").Locator("a.btn-outline-primary")));
});

await Tc("TC-D06", "Comment and prescription can be saved", async () =>
{
    string reason = await AcceptedForSantos();
    await OpenDoctorAppt("Accepted", reason);
    await doctor.Locator("#doctorComment").FillAsync("Take plenty of rest.");
    await doctor.Locator("#prescription").FillAsync("Paracetamol 500 mg, 3 times a day.");
    await doctor.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
    return ("Comment and prescription saved.", await Alert(doctor));
});

// ============================================================
// SUMMARY
// ============================================================
var moduleNames = new Dictionary<string, string>
{
    ["A"] = "Patient Management",
    ["B"] = "Doctor Management",
    ["C"] = "Appointment Management",
    ["D"] = "Consultation Records",
    ["E"] = "Appointment Tracking"
};

Console.WriteLine("==================================================");
Console.WriteLine("SUMMARY");
Console.WriteLine("==================================================");
foreach (var group in results.GroupBy(r => r.Id.Substring(3, 1)))
{
    int passed = group.Count(r => r.Pass);
    Console.WriteLine($"{group.Key}. {moduleNames[group.Key],-24} {passed}/{group.Count()} PASS");
}
Console.WriteLine($"TOTAL: {results.Count(r => r.Pass)}/{results.Count} PASS");

var failed = results.Where(r => !r.Pass).Select(r => r.Id).ToList();
if (failed.Count > 0)
    Console.WriteLine("FAILED: " + string.Join(", ", failed));
Console.WriteLine();

Console.WriteLine("Press Enter to close the browser.");
Console.ReadLine();