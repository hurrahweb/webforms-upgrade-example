using Dapper;
using WebFormsUpgrade.Database;
using WebFormsUpgrade.Domain;
using WebFormsUpgrade.Mail;

namespace WebFormsUpgrade.Accounts;

public record Profile(string UserName, string? FirstName, string? LastName, string DisplayName, string? Email, bool WantsEmail, int IssuePageSize);

public record ProjectChoice(int Id, string Name, bool IsNotified);

public class Profiles(Db db, Settings settings, MailQueue mail, TimeProvider clock)
{
    public static readonly IReadOnlyList<int> PageSizes = [5, 10, 15, 25, 50, 75, 100, 250];

    public async Task<Profile> GetAsync(Guid userId) => (await db.QueryAsync<Profile>(
        "SELECT UserName, FirstName, LastName, DisplayName, Email, WantsEmail, IssuePageSize FROM dbo.Users WHERE Id = @userId", new { userId })).Single();

    public async Task SaveDetailsAsync(Guid userId, string firstName, string lastName, string displayName, string email, string address)
    {
        string? oldEmail = null;
        await db.SaveAsync(async (connection, transaction) =>
        {
            oldEmail = await connection.ExecuteScalarAsync<string?>("""
                UPDATE dbo.Users SET FirstName = @firstName, LastName = @lastName, DisplayName = @displayName, Email = @email
                OUTPUT deleted.Email WHERE Id = @userId
                """, new { userId, firstName, lastName, displayName, email }, transaction);
            if (oldEmail == email) return;
            // a reset link that went to the old address must stop working
            await connection.ExecuteAsync("DELETE dbo.UserCodes WHERE UserId = @userId AND Purpose = @PasswordReset",
                new { userId, UserCodePurpose.PasswordReset }, transaction);
            await SecurityLog.AddAsync(connection, transaction, new(clock.GetUtcNow().UtcDateTime, "EmailChanged", userId, userId, address, null));
        });
        if (!string.IsNullOrEmpty(oldEmail) && oldEmail != email) mail.Add(AccountMails.EmailChanged(oldEmail, await settings.TextAsync("ApplicationTitle")));
    }

    public Task SavePageSizeAsync(Guid userId, int issuePageSize)
    {
        if (!PageSizes.Contains(issuePageSize)) throw new ArgumentOutOfRangeException(nameof(issuePageSize));
        return db.SaveAsync((connection, transaction) => connection.ExecuteAsync(
            "UPDATE dbo.Users SET IssuePageSize = @issuePageSize WHERE Id = @userId", new { userId, issuePageSize }, transaction));
    }

    public Task SaveWantsEmailAsync(Guid userId, bool wantsEmail) => db.SaveAsync((connection, transaction) => connection.ExecuteAsync(
        "UPDATE dbo.Users SET WantsEmail = @wantsEmail WHERE Id = @userId", new { userId, wantsEmail }, transaction));

    // the old rule: every public project, and the private projects of a member or manager
    private const string VisibleProjects = """
        FROM dbo.Projects p WHERE p.IsDisabled = 0 AND (p.AccessType = 1 OR p.AccessType = 2 AND (p.ManagerId = @userId
            OR EXISTS (SELECT 1 FROM dbo.ProjectMembers m WHERE m.ProjectId = p.Id AND m.UserId = @userId)))
        """;

    public Task<IReadOnlyList<ProjectChoice>> ProjectsAsync(Guid userId) => db.QueryAsync<ProjectChoice>($"""
        SELECT p.Id, p.Name, CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.ProjectSubscriptions s WHERE s.ProjectId = p.Id AND s.UserId = @userId) THEN 1 ELSE 0 END AS bit) AS IsNotified
        {VisibleProjects} ORDER BY p.Name
        """, new { userId });

    public Task AddProjectsAsync(Guid userId, int[] projectIds) => db.SaveAsync((connection, transaction) => connection.ExecuteAsync($"""
        INSERT dbo.ProjectSubscriptions (ProjectId, UserId) SELECT p.Id, @userId {VisibleProjects} AND p.Id IN @projectIds
            AND NOT EXISTS (SELECT 1 FROM dbo.ProjectSubscriptions s WHERE s.ProjectId = p.Id AND s.UserId = @userId)
        """, new { userId, projectIds }, transaction));

    public Task RemoveProjectsAsync(Guid userId, int[] projectIds) => db.SaveAsync((connection, transaction) => connection.ExecuteAsync(
        "DELETE dbo.ProjectSubscriptions WHERE UserId = @userId AND ProjectId IN @projectIds", new { userId, projectIds }, transaction));
}
