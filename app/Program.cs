using System.Runtime.InteropServices;
using Microsoft.Data.SqlClient;
using WebFormsUpgrade.Components;
using WebFormsUpgrade.Database;
using WebFormsUpgrade.Logging;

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

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

WebApplication app = builder.Build();

await using (SqlConnection connection = await db.OpenAsync())
{
    IReadOnlyList<string> pending = await SchemaUpdater.PendingAsync(connection);
    if (pending.Count > 0)
        throw new InvalidOperationException($"The database needs {string.Join(", ", pending)}. Run the app once with the argument update-database.");
}

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Logger.LogInformation("Started on {Runtime}", RuntimeInformation.FrameworkDescription);
app.Run();
