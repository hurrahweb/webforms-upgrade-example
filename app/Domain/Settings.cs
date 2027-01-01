using WebFormsUpgrade.Database;

namespace WebFormsUpgrade.Domain;

public enum Registration { Off = 0, Public = 1, Verified = 2 }

public class Settings(Db db, SecretText secrets)
{
    public async Task<string> TextAsync(string name)
    {
        string? stored = await db.ValueAsync<string>("SELECT Value FROM dbo.Settings WHERE Name = @name", new { name });
        if (string.IsNullOrEmpty(stored)) return SettingDefaults.Values.GetValueOrDefault(name, "");
        return SettingDefaults.Secret.Contains(name) ? secrets.Decrypt(stored) : stored;
    }

    public async Task<int> NumberAsync(string name) => int.TryParse(await TextAsync(name), out int number) ? number : 0;

    // the old installer wrote 0 and 1, and the old settings pages wrote False and True
    public async Task<bool> IsOnAsync(string name) => await TextAsync(name) is "1" or "True" or "true";

    public async Task<Registration> RegistrationAsync() =>
        await NumberAsync("UserRegistration") is int value && Enum.IsDefined((Registration)value) ? (Registration)value : Registration.Off;

    // links in emails use this setting, never the address of the request, which the sender of the request can choose
    public async Task<string> LinkAsync(string path) => $"{(await TextAsync("DefaultUrl")).TrimEnd('/')}/{path}";
}
