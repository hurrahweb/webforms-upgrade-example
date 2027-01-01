using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using WebFormsUpgrade.Domain;

namespace WebFormsUpgrade.Accounts;

public enum PasswordCheck { Wrong, Right, RightButOldHash }

public static class Passwords
{
    // PBKDF2 with SHA-512. 210,000 rounds is the OWASP advice, and the default of ASP.NET Core is 100,000
    private static readonly PasswordHasher<object> Hasher = new(Options.Create(new PasswordHasherOptions { IterationCount = 210_000 }));
    private static readonly object Nobody = new();
    private static readonly string UnknownUser = Hash(Guid.NewGuid().ToString());

    public static string Hash(string password) => Hasher.HashPassword(Nobody, password);

    public static PasswordCheck Check(string password, string? hash, string? oldSalt)
    {
        if (hash is null || oldSalt is not null)
        {
            SpendTime(password);
            return hash is not null && OldPasswords.Matches(password, hash, oldSalt!) ? PasswordCheck.RightButOldHash : PasswordCheck.Wrong;
        }
        return Hasher.VerifyHashedPassword(Nobody, hash, password) switch
        {
            PasswordVerificationResult.Success => PasswordCheck.Right,
            PasswordVerificationResult.SuccessRehashNeeded => PasswordCheck.RightButOldHash,
            _ => PasswordCheck.Wrong,
        };
    }

    // a refusal takes as long as a real check, so that the time does not show which names exist
    public static void SpendTime(string password) => Hasher.VerifyHashedPassword(Nobody, UnknownUser, password);
}
