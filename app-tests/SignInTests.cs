using System.Security.Cryptography;
using System.Text;
using WebFormsUpgrade.Accounts;
using Xunit;
using static WebFormsUpgrade.Accounts.Accounts;

namespace WebFormsUpgrade.AppTests;

public class SignInTests(Site site) : IClassFixture<Site>
{
    [Fact]
    public async Task The_right_password_works_in_any_case_of_the_name()
    {
        (Guid id, string name) = await site.AddUserAsync();
        AccountResult result = await site.Accounts().SignInAsync(name.ToUpperInvariant(), Site.Password, Site.Address);
        Assert.Equal((id, name), (result.User!.Id, result.User.UserName));
        Assert.Equal(["SignedIn"], await site.EventsAsync(id));
    }

    [Fact]
    public async Task Every_refusal_shows_the_same_message()
    {
        (_, string name) = await site.AddUserAsync();
        (_, string unapproved) = await site.AddUserAsync(isApproved: false);
        (Guid deletedId, string deleted) = await site.AddUserAsync();
        await site.RunAsync("UPDATE dbo.Users SET DeletedAt = SYSUTCDATETIME() WHERE Id = @deletedId", new { deletedId });
        (Guid emptyId, string empty) = await site.AddUserAsync();
        await site.RunAsync("UPDATE dbo.Users SET PasswordHash = NULL WHERE Id = @emptyId", new { emptyId });

        foreach ((string user, string password) in new[] { (name, "wrong"), (name, ""), (unapproved, Site.Password), (deleted, Site.Password), (empty, ""), ("no.body", "x"), ("' OR 1=1 --", "x") })
            Assert.Equal(new AccountResult(null, SignInRefused), await site.Accounts().SignInAsync(user, password, Site.Address));
    }

    [Theory]
    [InlineData("SHA1")]
    [InlineData("HMACSHA256")]
    public async Task A_password_from_the_old_app_works_and_gets_the_new_hash(string method)
    {
        (Guid id, string name) = await site.AddUserAsync();
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] text = Encoding.Unicode.GetBytes("old-password");
        byte[] repeatedSalt = [.. salt, .. salt, .. salt, .. salt];
        byte[] hash = method == "SHA1" ? SHA1.HashData([.. salt, .. text]) : HMACSHA256.HashData(repeatedSalt, text);
        await site.RunAsync("UPDATE dbo.Users SET PasswordHash = @Hash, OldPasswordSalt = @Salt WHERE Id = @id",
            new { id, Hash = Convert.ToBase64String(hash), Salt = Convert.ToBase64String(salt) });

        Assert.Null((await site.Accounts().SignInAsync(name, "other-password", Site.Address)).User);
        Assert.NotNull((await site.Accounts().SignInAsync(name, "old-password", Site.Address)).User);
        (string newHash, string? oldSalt) = (await site.Db.QueryAsync<(string, string?)>("SELECT PasswordHash, OldPasswordSalt FROM dbo.Users WHERE Id = @id", new { id })).Single();
        Assert.Null(oldSalt);
        Assert.Equal(PasswordCheck.Right, Passwords.Check("old-password", newHash, null));
        Assert.NotNull((await site.Accounts().SignInAsync(name, "old-password", Site.Address)).User);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_for_15_minutes()
    {
        (Guid id, string name) = await site.AddUserAsync();
        for (int i = 0; i < 5; i++) await site.Accounts().SignInAsync(name, "wrong", Site.Address);
        Assert.Null((await site.Accounts().SignInAsync(name, Site.Password, Site.Address)).User);
        Assert.Equal(["SignInFailed", "SignInFailed", "SignInFailed", "SignInFailed", "LockedOut", "SignInFailed"], await site.EventsAsync(id));

        site.Clock.Advance(LockTime - TimeSpan.FromSeconds(1));
        Assert.Null((await site.Accounts().SignInAsync(name, Site.Password, Site.Address)).User);
        site.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.NotNull((await site.Accounts().SignInAsync(name, Site.Password, Site.Address)).User);
    }

    [Fact]
    public async Task Wrong_passwords_count_for_10_minutes_and_until_the_right_one()
    {
        (_, string name) = await site.AddUserAsync();
        for (int round = 0; round < 2; round++)
        {
            for (int i = 0; i < 4; i++) await site.Accounts().SignInAsync(name, "wrong", Site.Address);
            site.Clock.Advance(TimeSpan.FromMinutes(10));
        }
        for (int i = 0; i < 4; i++) await site.Accounts().SignInAsync(name, "wrong", Site.Address);
        Assert.NotNull((await site.Accounts().SignInAsync(name, Site.Password, Site.Address)).User);
        for (int i = 0; i < 4; i++) await site.Accounts().SignInAsync(name, "wrong", Site.Address);
        Assert.NotNull((await site.Accounts().SignInAsync(name, Site.Password, Site.Address)).User);
    }

    [Fact]
    public async Task Tries_at_the_same_moment_cannot_pass_the_limit()
    {
        (Guid id, string name) = await site.AddUserAsync();
        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => site.Accounts().SignInAsync(name, "wrong", Site.Address)));
        Assert.Equal(5, await site.Db.ValueAsync<int>("SELECT COUNT(*) FROM dbo.SecurityLog WHERE UserId = @id AND Detail = 'Wrong password.'", new { id }));
    }

    [Fact]
    public async Task A_lock_from_the_old_app_has_no_end()
    {
        (Guid id, string name) = await site.AddUserAsync();
        await site.RunAsync("UPDATE dbo.Users SET LockedUntil = @LockedUntilUnlocked WHERE Id = @id", new { id, LockedUntilUnlocked });
        site.Clock.Advance(TimeSpan.FromDays(30));
        Assert.Null((await site.Accounts().SignInAsync(name, Site.Password, Site.Address)).User);

        await site.Accounts().SendResetLinkAsync(name, Site.Address);
        Assert.Null(await site.Accounts().ResetPasswordAsync(site.TakeCode(), "another-good-one", Site.Address));
        Assert.Null((await site.Accounts().SignInAsync(name, "another-good-one", Site.Address)).User);
    }

    [Fact]
    public async Task One_address_gets_a_limited_number_of_tries()
    {
        (_, string name) = await site.AddUserAsync();
        Accounts.Accounts accounts = site.Accounts(triesPerAddress: 3);
        for (int i = 0; i < 3; i++) Assert.Equal(SignInRefused, (await accounts.SignInAsync($"no.body{i}", "x", "2001:db8::1")).Error);
        Assert.Equal(AddressLimiter.Message, (await accounts.SignInAsync(name, Site.Password, "2001:db8::2")).Error);
        Assert.NotNull((await accounts.SignInAsync(name, Site.Password, "2001:db8:0:1::1")).User);
    }

    [Fact]
    public async Task A_right_password_does_not_use_up_tries()
    {
        (_, string name) = await site.AddUserAsync();
        Accounts.Accounts accounts = site.Accounts(triesPerAddress: 1);
        for (int i = 0; i < 3; i++) Assert.NotNull((await accounts.SignInAsync(name, Site.Password, Site.Address)).User);
    }
}
