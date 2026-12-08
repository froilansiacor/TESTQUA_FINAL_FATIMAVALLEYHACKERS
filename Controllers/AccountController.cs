using System.Security.Claims;
using ClinicSystem.Data;
using ClinicSystem.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace ClinicSystem.Controllers
{
    public class AccountController : Controller
    {
        private readonly ClinicStore _store;

        public AccountController(ClinicStore store)
        {
            _store = store;
        }

        // Step 1: choose Patient, Doctor or Admin
        [HttpGet]
        public IActionResult Login()
        {
            if (User.Identity.IsAuthenticated) return RedirectToHome();
            return View();
        }

        // Step 2: sign-in form for the chosen role
        [HttpGet]
        public IActionResult SignIn(string role, string returnUrl = null)
        {
            if (!IsValidRole(role)) return RedirectToAction(nameof(Login));

            ViewData["ReturnUrl"] = returnUrl;
            return View(new LoginViewModel { Role = role });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SignIn(LoginViewModel model, string returnUrl = null)
        {
            if (!IsValidRole(model.Role)) return RedirectToAction(nameof(Login));
            if (!ModelState.IsValid) return View(model);

            var user = _store.ValidateUser(model.Username, model.Password, model.Role);
            if (user == null)
            {
                ModelState.AddModelError(string.Empty,
                    $"Invalid username or password for a {model.Role.ToLower()} account.");
                return View(model);
            }

            await SignInAsync(user);

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);

            return RedirectToHome(user.Role);
        }

        // New patients create their own account
        [HttpGet]
        public IActionResult Register()
        {
            if (User.Identity.IsAuthenticated) return RedirectToHome();
            return View(new RegisterViewModel());
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (model.DateOfBirth.HasValue && model.DateOfBirth.Value.Date > DateTime.Today)
                ModelState.AddModelError(nameof(model.DateOfBirth), "Date of birth cannot be in the future.");

            if (!string.IsNullOrWhiteSpace(model.Username) && _store.UsernameExists(model.Username.Trim()))
                ModelState.AddModelError(nameof(model.Username), "That username is already taken.");

            if (!ModelState.IsValid) return View(model);

            var user = _store.RegisterPatient(model);
            await SignInAsync(user);

            TempData["Success"] = "Welcome to CareLink! Your account is ready. You can book your first appointment now.";
            return RedirectToAction("Index", "Portal");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        public IActionResult AccessDenied() => View();

        // ---- helpers ----

        private async Task SignInAsync(User user)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, user.Username),
                new Claim("FullName", user.FullName),
                new Claim(ClaimTypes.Role, user.Role)
            };
            if (user.PatientId.HasValue)
                claims.Add(new Claim("PatientId", user.PatientId.Value.ToString()));
            if (user.DoctorId.HasValue)
                claims.Add(new Claim("DoctorId", user.DoctorId.Value.ToString()));

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity));
        }

        private static bool IsValidRole(string role) => role == "Admin" || role == "Doctor" || role == "Patient";

        private IActionResult RedirectToHome(string role = null)
        {
            role ??= User.IsInRole("Admin") ? "Admin" : User.IsInRole("Doctor") ? "Doctor" : "Patient";
            return role switch
            {
                "Admin" => RedirectToAction("Index", "Home"),
                "Doctor" => RedirectToAction("Index", "DoctorPortal"),
                _ => RedirectToAction("Index", "Portal")
            };
        }
    }
}
