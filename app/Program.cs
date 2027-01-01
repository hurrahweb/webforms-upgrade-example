using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;
using WebFormsUpgrade.Accounts;
using WebFormsUpgrade.Components;
using WebFormsUpgrade.Database;
using WebFormsUpgrade.Domain;
using WebFormsUpgrade.Logging;
using WebFormsUpgrade.Mail;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

string connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Set the connection string ConnectionStrings:Default.");
Db db = new(connectionString);

// the running app only reads and writes rows, so a separate command changes the tables
if (args is ["update-database"])
{
    await using SqlConnection connection = await db.OpenAsync();
    foreach (string script in await SchemaUpdater.UpdateAsync(connection)) Console.WriteLine($"ran {script}");
    Console.WriteLine("The database is up to date.");
    return;
}

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options => options.UseUtcTimestamp = true);

DatabaseLoggerProvider databaseLog = new();
builder.Logging.AddProvider(databaseLog);
builder.Services.AddSingleton(databaseLog);
builder.Services.AddHostedService<LogWriter>();
builder.Services.AddSingleton(db);

// the same folder as in the migration. Without it, .NET chooses a folder for the account that runs the app
IDataProtectionBuilder keys = builder.Services.AddDataProtection().SetApplicationName(SecretText.ApplicationName);
if (builder.Configuration["KeyFolder"] is { Length: > 0 } keyFolder) keys.PersistKeysToFileSystem(new DirectoryInfo(keyFolder));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<SecretText>();
builder.Services.AddSingleton<Settings>();
builder.Services.AddSingleton<PasswordRules>();
builder.Services.AddSingleton(new AddressLimiter(builder.Configuration.GetValue("TriesPerAddress", 30)));
builder.Services.AddSingleton<MailQueue>();
builder.Services.AddSingleton<Accounts>();
builder.Services.AddSingleton<Profiles>();
builder.Services.AddSingleton<Setup>();
builder.Services.AddHostedService<MailSender>();
builder.Services.AddHostedService<Housekeeping>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(Sessions.Configure);
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AuthenticationStateProvider, OpenPageSessionCheck>();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

await using WebApplication app = builder.Build();

await using (SqlConnection connection = await db.OpenAsync())
{
    IReadOnlyList<string> pending = await SchemaUpdater.PendingAsync(connection);
    if (pending.Count > 0)
        throw new InvalidOperationException($"The database needs {string.Join(", ", pending)}. Run the app once with the argument update-database.");
}

if (args is ["set-up"])
{
    string site = Setup.Ask("Address of the site, for example https://issues.example.com");
    string name = Setup.Ask("Username of the first super user");
    string email = Setup.Ask("Email");
    string? problem = await app.Services.GetRequiredService<Setup>().RunAsync(site, name, email, Setup.Ask("Password", isSecret: true));
    Console.WriteLine(problem ?? "The super user can log in now.");
    Environment.ExitCode = problem is null ? 0 : 1;
    return;
}

if (!app.Environment.IsDevelopment()) app.UseHsts();
app.UseHttpsRedirection();
app.Use((context, next) =>
{
    // the address of a page can hold a one-time code, so other sites never see it
    context.Response.Headers["Referrer-Policy"] = "same-origin";
    return next();
});

app.MapStaticAssets();
app.MapPost("/account/log-out", async (HttpContext context) =>
{
    // .NET checks that the form comes from this site, and leaves the refusal to the endpoint
    if (context.Features.Get<IAntiforgeryValidationFeature>() is { IsValid: false }) return Results.BadRequest();
    await context.SignOutAsync();
    return Results.LocalRedirect("/");
}).WithMetadata(new RequireAntiforgeryTokenAttribute());
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Logger.LogInformation("Started on {Runtime}", RuntimeInformation.FrameworkDescription);
app.Run();
