using System.Text.RegularExpressions;

namespace WebFormsUpgrade.Accounts;

// the rules for names and addresses. The browser checks the same patterns while somebody types
public static partial class AccountText
{
    public const string EmailPattern = @"[^@\s<>,;]+@[^@\s<>,;]+\.[^@\s<>,;]+";
    public const string UserNamePattern = @"[^\s<>,;]([^<>,;]*[^\s<>,;])?";
    public const string NamePattern = @"[^<>]*";
    public const string BadUserName = "Do not use < > , ; or a space at the start or end.";
    public const string BadName = "A name cannot contain < or >.";
    public const int UserNameLength = 50;
    public const int NameLength = 100;
    public const int EmailLength = 256;
    public const int PasswordLength = 200;

    public static bool IsEmail(string text) => text.Length <= EmailLength && WholeEmail.IsMatch(text);

    public static bool IsUserName(string text) => text.Length <= UserNameLength && WholeUserName.IsMatch(text);

    [GeneratedRegex($@"\A{EmailPattern}\z")]
    private static partial Regex WholeEmail { get; }

    [GeneratedRegex($@"\A{UserNamePattern}\z")]
    private static partial Regex WholeUserName { get; }
}
