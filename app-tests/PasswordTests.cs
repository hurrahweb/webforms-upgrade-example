using WebFormsUpgrade.Accounts;
using WebFormsUpgrade.Mail;
using Xunit;
using static WebFormsUpgrade.Accounts.Accounts;

namespace WebFormsUpgrade.AppTests;

public class PasswordTests(Site site) : IClassFixture<Site>
{
    private const string NewPassword = "a-better-password-8";

    [Fact]
    public async Task A_reset_link_works_once_and_ends_the_sessions()
    {
        (Guid id, string name) = await site.AddUserAsync();
        SessionUser session = (await site.Accounts().SignInAsync(name, Site.Password, Site.Address)).User!;
        Assert.True(await site.Accounts().SessionIsValidAsync(id, session.SecurityStamp));

        await site.Accounts().SendResetLinkAsync(name, Site.Address);
        MailText mail = Assert.Single(site.TakeMails());
        Assert.Equal($"{name}@example.com", mail.To);
        Assert.Contains("https://issues.example.com/account/reset-password?code=", mail.Text);
        string code = mail.Text.Split("?code=")[1].Split('\n')[0].Trim();
        Assert.DoesNotContain(code, string.Join(' ', await site.Db.QueryAsync<string>("SELECT CONVERT(varchar(200), CodeHash, 2) FROM dbo.UserCodes")), StringComparison.OrdinalIgnoreCase);

        Assert.Null(await site.Accounts().ResetPasswordAsync(code, NewPassword, Site.Address));
        Assert.Equal(BadResetLink, await site.Accounts().ResetPasswordAsync(code, "yet-another-password", Site.Address));
        Assert.False(await site.Accounts().SessionIsValidAsync(id, session.SecurityStamp));
        Assert.Null((await site.Accounts().SignInAsync(name, Site.Password, Site.Address)).User);
        Assert.NotNull((await site.Accounts().SignInAsync(name, NewPassword, Site.Address)).User);
    }

    [Fact]
    public async Task A_reset_link_ends_after_an_hour_and_when_a_newer_one_exists()
    {
        (_, string name) = await site.AddUserAsync();
        await site.Accounts().SendResetLinkAsync(name, Site.Address);
        string first = site.TakeCode();
        await site.Accounts().SendResetLinkAsync(name, Site.Address);
        string second = site.TakeCode();
        Assert.Equal(BadResetLink, await site.Accounts().ResetPasswordAsync(first, NewPassword, Site.Address));
        site.Clock.Advance(ResetLinkTime);
        Assert.Equal(BadResetLink, await site.Accounts().ResetPasswordAsync(second, NewPassword, Site.Address));
        Assert.NotNull((await site.Accounts().SignInAsync(name, Site.Password, Site.Address)).User);
    }

    [Fact]
    public async Task A_refused_new_password_keeps_the_link_and_the_old_password()
    {
        (_, string name) = await site.AddUserAsync();
        await site.Accounts().SendResetLinkAsync(name, Site.Address);
        string code = site.TakeCode();
        Assert.Equal("Password length minimum: 12. Non-alphanumeric characters required: 0.", await site.Accounts().ResetPasswordAsync(code, "abc", Site.Address));
        Assert.NotNull((await site.Accounts().SignInAsync(name, Site.Password, Site.Address)).User);
        Assert.Null(await site.Accounts().ResetPasswordAsync(code, NewPassword, Site.Address));
    }

    [Fact]
    public async Task Nobody_learns_from_a_reset_which_accounts_exist()
    {
        (_, string unapproved) = await site.AddUserAsync(isApproved: false);
        Assert.Null(await site.Accounts().SendResetLinkAsync("no.body", Site.Address));
        Assert.Null(await site.Accounts().SendResetLinkAsync(unapproved, Site.Address));
        Assert.Empty(site.TakeMails());
    }

    [Fact]
    public async Task A_change_needs_the_current_password_and_ends_the_other_sessions()
    {
        (Guid id, string name) = await site.AddUserAsync();
        SessionUser session = (await site.Accounts().SignInAsync(name, Site.Password, Site.Address)).User!;
        Assert.Equal(WrongCurrentPassword, (await site.Accounts().ChangePasswordAsync(id, "wrong", NewPassword, Site.Address)).Error);
        Assert.NotNull((await site.Accounts().ChangePasswordAsync(id, Site.Password, "abc", Site.Address)).Error);
        Assert.True(await site.Accounts().SessionIsValidAsync(id, session.SecurityStamp));

        SessionUser renewed = (await site.Accounts().ChangePasswordAsync(id, Site.Password, NewPassword, Site.Address)).User!;
        Assert.False(await site.Accounts().SessionIsValidAsync(id, session.SecurityStamp));
        Assert.True(await site.Accounts().SessionIsValidAsync(id, renewed.SecurityStamp));
        Assert.Equal("PasswordChanged", (await site.EventsAsync(id))[^1]);
    }

    [Fact]
    public async Task Wrong_current_passwords_lock_like_wrong_sign_ins()
    {
        (Guid id, _) = await site.AddUserAsync();
        for (int i = 0; i < 5; i++) await site.Accounts().ChangePasswordAsync(id, "wrong", NewPassword, Site.Address);
        Assert.Equal(WrongCurrentPassword, (await site.Accounts().ChangePasswordAsync(id, Site.Password, NewPassword, Site.Address)).Error);
    }

    [Theory]
    [InlineData("qwerty123456", false)]
    [InlineData("QWERTY123456", false)]
    [InlineData("aaaaaaaaaaaaaa", false)]
    [InlineData("correct-horse-7", true)]
    public async Task A_new_site_refuses_common_passwords(string password, bool isGood) =>
        Assert.Equal(isGood ? null : PasswordRules.TooCommon, await site.Rules.ProblemAsync(password));
}

// a class of its own, because it changes a setting of the site
public class MigratedSiteTests(Site site) : IClassFixture<Site>
{
    [Fact]
    public async Task A_migrated_site_keeps_its_password_rule()
    {
        await site.SetAsync("MinimumPasswordLength", "7");
        Assert.Null(await site.Rules.ProblemAsync("password1"));
        Assert.Equal("Password length minimum: 7. Non-alphanumeric characters required: 0.", await site.Rules.ProblemAsync("secret"));
    }
}
