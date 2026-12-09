using Microsoft.Playwright;
using System.Text.RegularExpressions;

// ============================================================
// CLINIC SYSTEM - PLAYWRIGHT TEST SUITE
// MODULE A ONLY: Patient Management  TC-A01 .. TC-A15  (admin: /Patients)
//
// Before running:
//   1. Restart the ClinicSystem app so the in-memory data is fresh.
//   2. Keep it running, then run:  dotnet run
//      (or  dotnet run -- http://localhost:5080  to use another address)
//
// The script signs in once at the start (admin) as SETUP.
// ============================================================

string baseUrl = args.Length > 0 ? args[0].TrimEnd('/') : "http://localhost:5080";

const string AdminUser = "admin";
const string AdminPass = "admin123";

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
var admin = await adminCtx.NewPageAsync();
admin.SetDefaultTimeout(8000);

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

// ---------- unique test data ----------
string run = DateTime.Now.ToString("HHmmss");
int seq = 0;
string U(string prefix) => $"{prefix}{run}x{++seq}";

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
}
catch (Exception ex)
{
    Console.WriteLine("SETUP FAILED. Is the ClinicSystem app running at " + baseUrl + " ?");
    Console.WriteLine(ex.Message);
    return;
}

// ---------- page helpers ----------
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

// ============================================================
// SUMMARY
// ============================================================
Console.WriteLine("==================================================");
Console.WriteLine("SUMMARY");
Console.WriteLine("==================================================");
Console.WriteLine($"A. Patient Management         {results.Count(r => r.Pass)}/{results.Count} PASS");

var failed = results.Where(r => !r.Pass).Select(r => r.Id).ToList();
if (failed.Count > 0)
    Console.WriteLine("FAILED: " + string.Join(", ", failed));
Console.WriteLine();

Console.WriteLine("Press Enter to close the browser.");
Console.ReadLine();