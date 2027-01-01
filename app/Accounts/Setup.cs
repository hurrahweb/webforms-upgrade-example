using System.Text;
using Dapper;
using WebFormsUpgrade.Database;
using WebFormsUpgrade.Domain;

namespace WebFormsUpgrade.Accounts;

// makes the first super user from the server's command line, so that no default password exists and no web page can be reached first by a stranger
public class Setup(Db db, Accounts accounts, PasswordRules rules)
{
    // the message to show, or null when it worked
    public async Task<string?> RunAsync(string siteAddress, string userName, string email, string password)
    {
        if (!Uri.TryCreate(siteAddress, UriKind.Absolute, out Uri? site) || site.Scheme is not ("https" or "http")) return "The site address must start with https://.";
        if (!AccountText.IsUserName(userName)) return AccountText.BadUserName;
        if (!AccountText.IsEmail(email)) return "Email format is invalid.";
        if (await rules.ProblemAsync(password) is string problem) return problem;

        string? refused = null;
        await db.SaveAsync(async (connection, transaction) =>
        {
            int superUsers = await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.Id = ur.RoleId WHERE r.ProjectId IS NULL", transaction: transaction);
            if (superUsers > 0)
            {
                refused = "This site already has a super user.";
                return;
            }
            SessionUser user = await accounts.AddUserAsync(connection, transaction, new(userName, email, null, null, userName, password), isApproved: true);
            await connection.ExecuteAsync("""
                IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE ProjectId IS NULL)
                    INSERT dbo.Roles (Name, Description) VALUES ('Super Users', 'A role for application super users');
                INSERT dbo.UserRoles (UserId, RoleId) SELECT @Id, MIN(Id) FROM dbo.Roles WHERE ProjectId IS NULL;
                DELETE dbo.Settings WHERE Name = 'DefaultUrl';
                INSERT dbo.Settings (Name, Value) VALUES ('DefaultUrl', @Site);
                """, new { user.Id, Site = site.ToString() }, transaction);
        });
        return refused;
    }

    public static string Ask(string question, bool isSecret = false)
    {
        Console.Write($"{question}: ");
        if (!isSecret || Console.IsInputRedirected) return Console.ReadLine()?.Trim() ?? "";
        StringBuilder text = new();
        while (Console.ReadKey(intercept: true) is { Key: not ConsoleKey.Enter } key)
        {
            if (key.Key == ConsoleKey.Backspace) text.Length = Math.Max(0, text.Length - 1);
            else if (!char.IsControl(key.KeyChar)) text.Append(key.KeyChar);
        }
        Console.WriteLine();
        return text.ToString();
    }
}
