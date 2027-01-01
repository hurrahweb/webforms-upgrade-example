using Dapper;
using Microsoft.Data.SqlClient;
using WebFormsUpgrade.Database;
using WebFormsUpgrade.Domain;

namespace WebFormsUpgrade.Accounts;

// once a day, deletes security events after the time in the settings, and codes that ended
public sealed class Housekeeping(Db db, Settings settings, TimeProvider clock, ILogger<Housekeeping> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        using PeriodicTimer day = new(TimeSpan.FromDays(1), clock);
        do
        {
            try
            {
                await CleanAsync();
            }
            catch (SqlException error)
            {
                log.LogError(error, "The daily cleanup failed");
            }
        }
        while (await day.WaitForNextTickAsync(stopping));
    }

    public async Task CleanAsync()
    {
        DateTime now = clock.GetUtcNow().UtcDateTime;
        int days = Math.Max(1, await settings.NumberAsync("SecurityLogDays"));
        // an ended confirmation code stays for 30 days, because its owner can ask for a new one
        await db.SaveAsync((connection, transaction) => connection.ExecuteAsync("""
            DELETE dbo.SecurityLog WHERE CreatedAt < @LogStart;
            DELETE dbo.UserCodes WHERE ExpiresAt < CASE Purpose WHEN @EmailConfirmation THEN @ConfirmationStart ELSE @now END;
            """, new { now, LogStart = now.AddDays(-days), ConfirmationStart = now.AddDays(-30), UserCodePurpose.EmailConfirmation }, transaction));
    }
}
