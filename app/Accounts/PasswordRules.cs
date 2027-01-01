using WebFormsUpgrade.Domain;

namespace WebFormsUpgrade.Accounts;

public class PasswordRules(Settings settings)
{
    public const string TooCommon = "Too many people use this password. Please choose another one.";

    // a migrated site keeps its old rule, without the list, until a super user raises the minimum to this length
    public const int ModernMinimum = 12;

    private static readonly Lazy<HashSet<string>> Common = new(() =>
    {
        using Stream stream = typeof(PasswordRules).Assembly.GetManifestResourceStream("common-passwords.txt")!;
        using StreamReader reader = new(stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(line => line[0] != '#').ToHashSet(StringComparer.OrdinalIgnoreCase);
    });

    // the message to show, or null when the password is good
    public async Task<string?> ProblemAsync(string password)
    {
        int minimum = Math.Max(1, await settings.NumberAsync("MinimumPasswordLength"));
        if (password.Length < minimum) return $"Password length minimum: {minimum}. Non-alphanumeric characters required: 0.";
        return minimum >= ModernMinimum && (password.Distinct().Count() < 5 || Common.Value.Contains(password)) ? TooCommon : null;
    }
}
