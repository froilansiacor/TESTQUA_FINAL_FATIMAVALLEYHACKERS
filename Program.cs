using ClinicSystem.Data;
using Microsoft.AspNetCore.Authentication.Cookies;

// Find the project folder (the one that holds wwwroot), even when the app is
// started from the bin folder or by double-clicking the .exe.
var contentRoot = Directory.GetCurrentDirectory();
if (!Directory.Exists(Path.Combine(contentRoot, "wwwroot")))
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir != null && !File.Exists(Path.Combine(dir.FullName, "ClinicSystem.csproj")))
        dir = dir.Parent;
    if (dir != null) contentRoot = dir.FullName;
}

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = contentRoot
});

builder.Services.AddControllersWithViews();

// In-memory data store (no database). Data resets when the app restarts.
builder.Services.AddSingleton<ClinicStore>();

// Cookie authentication for the Login page
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    });

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// Open the site in the default browser as soon as the server has started
app.Lifetime.ApplicationStarted.Register(() =>
{
    try
    {
        var url = (app.Urls.FirstOrDefault() ?? "http://localhost:5080")
            .Replace("[::]", "localhost")
            .Replace("0.0.0.0", "localhost");

        System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
    }
    catch
    {
        // If the browser can't be opened, just open the address manually.
    }
});

app.Run();
