using System.Security.Cryptography;
using Dapper;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Time.Testing;
using WebFormsUpgrade.Accounts;
using WebFormsUpgrade.Database;
using WebFormsUpgrade.Domain;
using WebFormsUpgrade.Mail;
using Xunit;

namespace WebFormsUpgrade.AppTests;

// a throwaway database on the server in TEST_SQL, with the account services and a clock that the test moves
public sealed class Site : IAsyncLifetime
{
    public const string Password = "correct-horse-7";
    public const string Address = "192.0.2.1";

    private static readonly string Server = Environment.GetEnvironmentVariable("TEST_SQL") ?? throw new InvalidOperationException("Set TEST_SQL.");
    private readonly string _name = $"wfu_test_app_{Guid.NewGuid():N}";

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));
    public MailQueue Mail { get; } = new();
    public Db Db { get; private set; } = null!;
    public Settings Settings { get; private set; } = null!;
    public PasswordRules Rules { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await RunOnServerAsync($"CREATE DATABASE [{_name}]");
        Db = new(new SqlConnectionStringBuilder(Server) { InitialCatalog = _name }.ConnectionString);
        await using (SqlConnection connection = await Db.OpenAsync()) await SchemaUpdater.UpdateAsync(connection);
        Settings = new(Db, new SecretText(new EphemeralDataProtectionProvider()));
        Rules = new(Settings);
        await SetAsync("DefaultUrl", "https://issues.example.com/");
    }

    public async ValueTask DisposeAsync()
    {
        SqlConnection.ClearAllPools();
        await RunOnServerAsync($"DROP DATABASE IF EXISTS [{_name}]");
    }

    public Accounts.Accounts Accounts(int triesPerAddress = 1000) => new(Db, Settings, Rules, new AddressLimiter(triesPerAddress), Mail, Clock);

    public Profiles Profiles() => new(Db, Settings, Mail, Clock);

    public Task SetAsync(string name, string value) => RunAsync("DELETE dbo.Settings WHERE Name = @name; INSERT dbo.Settings (Name, Value) VALUES (@name, @value)", new { name, value });

    public Task RunAsync(string sql, object? values = null) => Db.SaveAsync((connection, transaction) => connection.ExecuteAsync(sql, values, transaction));

    public async Task<(Guid Id, string Name)> AddUserAsync(bool isApproved = true)
    {
        string name = $"user.{RandomNumberGenerator.GetHexString(8, lowercase: true)}";
        SessionUser? user = null;
        await Db.SaveAsync(async (connection, transaction) =>
            user = await Accounts().AddUserAsync(connection, transaction, new(name, $"{name}@example.com", "Test", "User", "Test User", Password), isApproved));
        return (user!.Id, name);
    }

    public async Task<int> AddProjectAsync(Guid managerId, ProjectAccess access)
    {
        string name = $"Project {RandomNumberGenerator.GetHexString(8)}";
        return await Db.ValueAsync<int>("""
            INSERT dbo.Projects (Name, Code, Description, AccessType, ManagerId, CreatedById, AttachmentStorage, UploadFolder)
            OUTPUT inserted.Id VALUES (@name, @name, '', @access, @managerId, @managerId, 0, '')
            """, new { name, access, managerId });
    }

    public IReadOnlyList<MailText> TakeMails()
    {
        List<MailText> mails = [];
        while (Mail.Mails.TryRead(out MailText? mail)) mails.Add(mail);
        return mails;
    }

    public string TakeCode() => TakeMails().Single(mail => mail.Text.Contains("?code=")).Text.Split("?code=")[1].Split('\n')[0].Trim();

    public Task<IReadOnlyList<string>> EventsAsync(Guid userId) =>
        Db.QueryAsync<string>("SELECT Event FROM dbo.SecurityLog WHERE UserId = @userId ORDER BY Id", new { userId });

    private static async Task RunOnServerAsync(string sql)
    {
        await using SqlConnection connection = new(Server);
        await connection.OpenAsync();
        await connection.ExecuteAsync(sql, commandTimeout: 120);
    }
}
