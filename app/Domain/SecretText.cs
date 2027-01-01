using Microsoft.AspNetCore.DataProtection;

namespace WebFormsUpgrade.Domain;

// encrypts the mail password and the directory password. The app and the migration must use the same key folder
public class SecretText(IDataProtectionProvider provider)
{
    public const string ApplicationName = "webforms-upgrade-example";

    private readonly IDataProtector _protector = provider.CreateProtector("Settings");

    public static SecretText FromFolder(string keyFolder) =>
        new(DataProtectionProvider.Create(new DirectoryInfo(keyFolder), options => options.SetApplicationName(ApplicationName)));

    public string Encrypt(string text) => _protector.Protect(text);

    public string Decrypt(string text) => _protector.Unprotect(text);
}
