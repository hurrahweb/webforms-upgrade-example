using System.Security.Cryptography;
using System.Text;
using Dapper;
using Microsoft.Data.SqlClient;
using WebFormsUpgrade.Database;
using WebFormsUpgrade.Domain;
using WebFormsUpgrade.Mail;

namespace WebFormsUpgrade.Accounts;

public record SessionUser(Guid Id, string UserName, Guid SecurityStamp);

public record NewAccount(string UserName, string Email, string? FirstName, string? LastName, string? DisplayName, string Password);

// either the user, or the message to show
public record AccountResult(SessionUser? User, string? Error);

public class Accounts(Db db, Settings settings, PasswordRules rules, AddressLimiter limiter, MailQueue mail, TimeProvider clock)
{
    public const string SignInRefused = "Your login attempt was not successful. Please try again.";
    public const string NameInUse = "Please enter a different user name.";
    public const string BadResetLink = "The password reset token is invalid.";
    public const string WrongCurrentPassword = "The current password is not correct.";

    public static readonly DateTime LockedUntilUnlocked = new(9999, 12, 31);
    public static readonly TimeSpan LockTime = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan ResetLinkTime = TimeSpan.FromHours(1);
    public static readonly TimeSpan ConfirmationLinkTime = TimeSpan.FromHours(24);
    public const int MaxWrongPasswords = 5;
    private static readonly TimeSpan WrongPasswordWindow = TimeSpan.FromMinutes(10);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<AccountResult> SignInAsync(string userName, string password, string address)
    {
        if (limiter.IsBlocked(address)) return new(null, AddressLimiter.Message);

        UserRow? user = await FindAsync("UserName = @userName", new { userName });
        bool canSignIn = user is { IsApproved: true, DeletedAt: null };
        if (!canSignIn) Passwords.SpendTime(password);
        if (canSignIn && await PasswordIsRightAsync(user!, password, address))
        {
            await db.SaveAsync(async (connection, transaction) =>
            {
                await connection.ExecuteAsync("UPDATE dbo.Users SET LastSignInAt = @Now WHERE Id = @Id", new { Now, user!.Id }, transaction);
                await LogAsync(connection, transaction, "SignedIn", user.Id, address);
            });
            return new(new(user!.Id, user.UserName, user.SecurityStamp), null);
        }

        limiter.Count(address);
        // the typed name is not logged, because people type a password there by mistake
        if (!canSignIn) await LogAsync("SignInFailed", user?.Id, address);
        return new(null, SignInRefused);
    }

    // false as soon as the password changes, or a super user turns off or deletes the account
    public async Task<bool> SessionIsValidAsync(Guid userId, Guid securityStamp) =>
        await db.ValueAsync<int>("SELECT COUNT(*) FROM dbo.Users WHERE Id = @userId AND SecurityStamp = @securityStamp AND IsApproved = 1 AND DeletedAt IS NULL",
            new { userId, securityStamp }) == 1;

    public async Task<AccountResult> RegisterAsync(NewAccount account, string address)
    {
        Registration registration = await settings.RegistrationAsync();
        if (registration == Registration.Off) throw new InvalidOperationException("Registration is turned off.");
        if (!limiter.Count(address)) return new(null, AddressLimiter.Message);
        if (await rules.ProblemAsync(account.Password) is string problem) return new(null, problem);

        bool isApproved = registration == Registration.Public;
        string code = NewCode();
        string displayName = string.IsNullOrWhiteSpace(account.DisplayName) ? account.UserName : account.DisplayName;
        SessionUser? user = null;
        try
        {
            await db.SaveAsync(async (connection, transaction) =>
            {
                user = await AddUserAsync(connection, transaction, account with { DisplayName = displayName }, isApproved);
                await connection.ExecuteAsync("""
                    INSERT dbo.ProjectMembers (ProjectId, UserId) SELECT DISTINCT ProjectId, @Id FROM dbo.Roles WHERE IsAutoAssigned = 1 AND ProjectId IS NOT NULL;
                    INSERT dbo.UserRoles (UserId, RoleId) SELECT @Id, Id FROM dbo.Roles WHERE IsAutoAssigned = 1 AND ProjectId IS NOT NULL;
                    """, new { user.Id }, transaction);
                if (!isApproved) await ReplaceCodeAsync(connection, transaction, user.Id, UserCodePurpose.EmailConfirmation, code, ConfirmationLinkTime);
                await LogAsync(connection, transaction, "UserRegistered", user.Id, address);
            });
        }
        catch (SqlException error) when (error.Number is 2601 or 2627)
        {
            return new(null, NameInUse);
        }

        string title = await settings.TextAsync("ApplicationTitle");
        mail.Add(AccountMails.Registered(account.Email, displayName, account.UserName, Now));
        if (!isApproved) mail.Add(AccountMails.Confirm(account.Email, title, displayName, await settings.LinkAsync($"account/verify?code={code}")));
        return new(user, null);
    }

    // also used for the first super user
    public async Task<SessionUser> AddUserAsync(SqlConnection connection, SqlTransaction transaction, NewAccount account, bool isApproved) =>
        await connection.QuerySingleAsync<SessionUser>("""
            INSERT dbo.Users (UserName, Email, FirstName, LastName, DisplayName, PasswordHash, IsApproved, CreatedAt, PasswordChangedAt)
            OUTPUT inserted.Id, inserted.UserName, inserted.SecurityStamp
            VALUES (@UserName, @Email, @FirstName, @LastName, @DisplayName, @PasswordHash, @isApproved, @Now, @Now)
            """,
            new { account.UserName, account.Email, account.FirstName, account.LastName, account.DisplayName, PasswordHash = Passwords.Hash(account.Password), isApproved, Now },
            transaction);

    public async Task<bool> ConfirmEmailAsync(string code, string address)
    {
        bool confirmed = false;
        await db.SaveAsync(async (connection, transaction) =>
        {
            if (await UseCodeAsync(connection, transaction, UserCodePurpose.EmailConfirmation, code) is not Guid userId) return;
            confirmed = await connection.ExecuteAsync("UPDATE dbo.Users SET IsApproved = 1 WHERE Id = @userId AND DeletedAt IS NULL",
                new { userId }, transaction) == 1;
            if (confirmed) await LogAsync(connection, transaction, "EmailConfirmed", userId, address);
        });
        return confirmed;
    }

    // the answer on the page is always the same, so that nobody can find out which names exist
    public async Task<string?> SendNewConfirmationAsync(string userName, string address)
    {
        if (!limiter.Count(address)) return AddressLimiter.Message;
        UserRow? user = await FindAsync("""
            UserName = @userName AND IsApproved = 0 AND DeletedAt IS NULL AND Email <> ''
                AND EXISTS (SELECT 1 FROM dbo.UserCodes c WHERE c.UserId = Users.Id AND c.Purpose = @Purpose)
            """, new { userName, Purpose = UserCodePurpose.EmailConfirmation });
        if (user is null) return null;

        string code = NewCode();
        await db.SaveAsync((connection, transaction) =>
            ReplaceCodeAsync(connection, transaction, user.Id, UserCodePurpose.EmailConfirmation, code, ConfirmationLinkTime));
        mail.Add(AccountMails.Confirm(user.Email!, await settings.TextAsync("ApplicationTitle"), user.DisplayName, await settings.LinkAsync($"account/verify?code={code}")));
        return null;
    }

    public async Task<string?> SendResetLinkAsync(string userName, string address)
    {
        if (!limiter.Count(address)) return AddressLimiter.Message;
        UserRow? user = await FindAsync("UserName = @userName AND IsApproved = 1 AND DeletedAt IS NULL AND Email <> ''", new { userName });
        if (user is null) return null;

        string code = NewCode();
        await db.SaveAsync(async (connection, transaction) =>
        {
            await ReplaceCodeAsync(connection, transaction, user.Id, UserCodePurpose.PasswordReset, code, ResetLinkTime);
            await LogAsync(connection, transaction, "PasswordResetAsked", user.Id, address);
        });
        mail.Add(AccountMails.Reset(user.Email!, await settings.TextAsync("ApplicationTitle"), await settings.LinkAsync($"account/reset-password?code={code}")));
        return null;
    }

    public async Task<string?> ResetPasswordAsync(string code, string newPassword, string address)
    {
        if (limiter.IsBlocked(address)) return AddressLimiter.Message;
        if (await rules.ProblemAsync(newPassword) is string problem) return problem;

        bool changed = false;
        await db.SaveAsync(async (connection, transaction) =>
        {
            if (await UseCodeAsync(connection, transaction, UserCodePurpose.PasswordReset, code) is not Guid userId) return;
            changed = await SetPasswordAsync(connection, transaction, userId, newPassword) is not null;
            if (changed) await LogAsync(connection, transaction, "PasswordReset", userId, address);
        });
        if (changed) return null;
        limiter.Count(address);
        return BadResetLink;
    }

    public async Task<AccountResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, string address)
    {
        // a stranger at an open session must not be able to guess either, so this counts like a sign-in
        UserRow? user = await FindAsync("Id = @userId AND IsApproved = 1 AND DeletedAt IS NULL", new { userId });
        if (user is null || !await PasswordIsRightAsync(user, currentPassword, address)) return new(null, WrongCurrentPassword);
        if (await rules.ProblemAsync(newPassword) is string problem) return new(null, problem);

        Guid? securityStamp = null;
        await db.SaveAsync(async (connection, transaction) =>
        {
            securityStamp = await SetPasswordAsync(connection, transaction, userId, newPassword);
            if (securityStamp is not null) await LogAsync(connection, transaction, "PasswordChanged", userId, address, userId);
        });
        return securityStamp is Guid stamp ? new(new(userId, user.UserName, stamp), null) : new(null, WrongCurrentPassword);
    }

    // turning an account off also removes its codes, so that an old confirmation link cannot turn it on again
    public Task SetApprovedAsync(Guid userId, bool isApproved, Guid actorId, string address) =>
        db.SaveAsync(async (connection, transaction) =>
        {
            await connection.ExecuteAsync("""
                UPDATE dbo.Users SET IsApproved = @isApproved, SecurityStamp = NEWID() WHERE Id = @userId;
                DELETE dbo.UserCodes WHERE UserId = @userId AND Purpose IN (@PasswordReset, @EmailConfirmation);
                """, new { userId, isApproved, UserCodePurpose.PasswordReset, UserCodePurpose.EmailConfirmation }, transaction);
            await LogAsync(connection, transaction, isApproved ? "UserAuthorized" : "UserUnauthorized", userId, address, actorId);
        });

    private async Task<bool> PasswordIsRightAsync(UserRow user, string password, string address)
    {
        // the try is counted before the check, so that many tries at the same moment cannot pass the limit
        DateTime now = Now;
        int? tries = await db.ValueAsync<int?>("""
            UPDATE dbo.Users SET
                FailedPasswords = CASE WHEN FirstFailedPasswordAt > @WindowStart THEN FailedPasswords + 1 ELSE 1 END,
                FirstFailedPasswordAt = CASE WHEN FirstFailedPasswordAt > @WindowStart THEN FirstFailedPasswordAt ELSE @now END,
                LockedUntil = CASE WHEN FirstFailedPasswordAt > @WindowStart AND FailedPasswords + 1 >= @MaxWrongPasswords THEN @LockEnd END
            OUTPUT inserted.FailedPasswords
            WHERE Id = @Id AND (LockedUntil IS NULL OR LockedUntil <= @now)
            """, new { user.Id, now, WindowStart = now - WrongPasswordWindow, LockEnd = now + LockTime, MaxWrongPasswords });
        if (tries is null)
        {
            Passwords.SpendTime(password);
            await LogAsync("SignInFailed", user.Id, address, "The account is locked.");
            return false;
        }

        PasswordCheck check = Passwords.Check(password, user.PasswordHash, user.OldPasswordSalt);
        if (check == PasswordCheck.Wrong)
        {
            await LogAsync(tries >= MaxWrongPasswords ? "LockedOut" : "SignInFailed", user.Id, address, "Wrong password.");
            return false;
        }

        await db.SaveAsync(async (connection, transaction) =>
        {
            await connection.ExecuteAsync("""
                UPDATE dbo.Users SET FailedPasswords = 0, FirstFailedPasswordAt = NULL, LockedUntil = NULL WHERE Id = @Id AND (LockedUntil IS NULL OR LockedUntil < @LockedUntilUnlocked)
                """, new { user.Id, LockedUntilUnlocked }, transaction);
            // the hash can have changed since it was read, and then the newer one stays
            if (check == PasswordCheck.RightButOldHash)
                await connection.ExecuteAsync("UPDATE dbo.Users SET PasswordHash = @NewHash, OldPasswordSalt = NULL WHERE Id = @Id AND PasswordHash = @PasswordHash",
                    new { user.Id, user.PasswordHash, NewHash = Passwords.Hash(password) }, transaction);
        });
        return true;
    }

    // ends every other session. A lock that only a super user can remove stays
    private async Task<Guid?> SetPasswordAsync(SqlConnection connection, SqlTransaction transaction, Guid userId, string password) =>
        await connection.ExecuteScalarAsync<Guid?>("""
            DELETE dbo.UserCodes WHERE UserId = @userId AND Purpose = @PasswordReset;
            UPDATE dbo.Users SET PasswordHash = @Hash, OldPasswordSalt = NULL, PasswordChangedAt = @Now, SecurityStamp = NEWID(),
                FailedPasswords = 0, FirstFailedPasswordAt = NULL, LockedUntil = CASE WHEN LockedUntil = @LockedUntilUnlocked THEN LockedUntil END
            OUTPUT inserted.SecurityStamp
            WHERE Id = @userId AND IsApproved = 1 AND DeletedAt IS NULL;
            """, new { userId, Hash = Passwords.Hash(password), Now, LockedUntilUnlocked, UserCodePurpose.PasswordReset }, transaction);

    private static string NewCode() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    private static byte[] HashCode(string code) => SHA256.HashData(Encoding.UTF8.GetBytes(code));

    private async Task ReplaceCodeAsync(SqlConnection connection, SqlTransaction transaction, Guid userId, UserCodePurpose purpose, string code, TimeSpan lifetime) =>
        await connection.ExecuteAsync("""
            DELETE dbo.UserCodes WHERE UserId = @userId AND Purpose = @purpose;
            INSERT dbo.UserCodes (UserId, Purpose, CodeHash, CreatedAt, ExpiresAt) VALUES (@userId, @purpose, @CodeHash, @Now, @ExpiresAt);
            """, new { userId, purpose, CodeHash = HashCode(code), Now, ExpiresAt = Now + lifetime }, transaction);

    // deleting the row is what makes a code work only once
    private async Task<Guid?> UseCodeAsync(SqlConnection connection, SqlTransaction transaction, UserCodePurpose purpose, string code) =>
        await connection.ExecuteScalarAsync<Guid?>(
            "DELETE dbo.UserCodes OUTPUT deleted.UserId WHERE Purpose = @purpose AND CodeHash = @CodeHash AND ExpiresAt > @Now",
            new { purpose, CodeHash = HashCode(code), Now }, transaction);

    private async Task<UserRow?> FindAsync(string where, object values) => (await db.QueryAsync<UserRow>($"""
        SELECT Id, UserName, DisplayName, Email, PasswordHash, OldPasswordSalt, SecurityStamp, IsApproved, DeletedAt FROM dbo.Users WHERE {where}
        """, values)).SingleOrDefault();

    private Task LogAsync(string name, Guid? userId, string address, string? detail = null) =>
        db.SaveAsync((connection, transaction) => LogAsync(connection, transaction, name, userId, address, detail: detail));

    private Task LogAsync(SqlConnection connection, SqlTransaction transaction, string name, Guid? userId, string address, Guid? actorId = null, string? detail = null) =>
        SecurityLog.AddAsync(connection, transaction, new(Now, name, userId, actorId, address, detail));

    private sealed class UserRow
    {
        public Guid Id { get; init; }
        public string UserName { get; init; } = "";
        public string DisplayName { get; init; } = "";
        public string? Email { get; init; }
        public string? PasswordHash { get; init; }
        public string? OldPasswordSalt { get; init; }
        public Guid SecurityStamp { get; init; }
        public bool IsApproved { get; init; }
        public DateTime? DeletedAt { get; init; }
    }
}
