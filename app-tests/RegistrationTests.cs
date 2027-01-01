using WebFormsUpgrade.Accounts;
using WebFormsUpgrade.Domain;
using WebFormsUpgrade.Mail;
using Xunit;
using static WebFormsUpgrade.Accounts.Accounts;

namespace WebFormsUpgrade.AppTests;

public class RegistrationTests(Site site) : IClassFixture<Site>
{
    private static NewAccount Account(string name) => new(name, $"{name}@example.com", "Ivy", "Moss", "Ivy Moss", Site.Password);

    [Fact]
    public async Task A_confirmed_registration_needs_the_link_before_the_first_sign_in()
    {
        await site.SetAsync("UserRegistration", "2");
        (Guid managerId, _) = await site.AddUserAsync();
        int project = await site.AddProjectAsync(managerId, ProjectAccess.Public);
        await site.RunAsync("""
            INSERT dbo.Roles (ProjectId, Name, Description, IsAutoAssigned) VALUES (@project, 'Readers', '', 1), (@project, 'Others', '', 0), (NULL, 'Super Users', '', 1)
            """, new { project });

        SessionUser user = (await site.Accounts().RegisterAsync(Account("ivy.moss"), Site.Address)).User!;
        IReadOnlyList<MailText> mails = site.TakeMails();
        Assert.Equal(["New User Registration", "Steps to activate your new account..."], mails.Select(mail => mail.Subject));
        Assert.Equal(["Readers"], await site.Db.QueryAsync<string>("SELECT r.Name FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.Id = ur.RoleId WHERE ur.UserId = @Id", new { user.Id }));
        Assert.Equal([project], await site.Db.QueryAsync<int>("SELECT ProjectId FROM dbo.ProjectMembers WHERE UserId = @Id", new { user.Id }));
        Assert.Null((await site.Accounts().SignInAsync("ivy.moss", Site.Password, Site.Address)).User);

        string code = mails[1].Text.Split("?code=")[1].Split('\n')[0].Trim();
        Assert.True(await site.Accounts().ConfirmEmailAsync(code, Site.Address));
        Assert.False(await site.Accounts().ConfirmEmailAsync(code, Site.Address));
        Assert.NotNull((await site.Accounts().SignInAsync("ivy.moss", Site.Password, Site.Address)).User);
    }

    [Fact]
    public async Task An_ended_confirmation_link_can_be_replaced()
    {
        await site.SetAsync("UserRegistration", "2");
        await site.Accounts().RegisterAsync(Account("late.user"), Site.Address);
        string code = site.TakeCode();
        site.Clock.Advance(ConfirmationLinkTime);
        Assert.False(await site.Accounts().ConfirmEmailAsync(code, Site.Address));
        await new Housekeeping(site.Db, site.Settings, site.Clock, Microsoft.Extensions.Logging.Abstractions.NullLogger<Housekeeping>.Instance).CleanAsync();
        await site.Accounts().SendNewConfirmationAsync("late.user", Site.Address);
        Assert.True(await site.Accounts().ConfirmEmailAsync(site.TakeCode(), Site.Address));
    }

    [Fact]
    public async Task A_link_cannot_turn_on_an_account_that_an_admin_turned_off()
    {
        await site.SetAsync("UserRegistration", "2");
        (Guid adminId, _) = await site.AddUserAsync();
        SessionUser user = (await site.Accounts().RegisterAsync(Account("bad.actor"), Site.Address)).User!;
        string code = site.TakeCode();
        await site.Accounts().SetApprovedAsync(user.Id, false, adminId, Site.Address);
        Assert.False(await site.Accounts().ConfirmEmailAsync(code, Site.Address));
        await site.Accounts().SendNewConfirmationAsync("bad.actor", Site.Address);
        Assert.Empty(site.TakeMails());
    }

    [Fact]
    public async Task Turning_an_account_off_ends_its_sessions()
    {
        (Guid id, string name) = await site.AddUserAsync();
        (Guid adminId, _) = await site.AddUserAsync();
        SessionUser session = (await site.Accounts().SignInAsync(name, Site.Password, Site.Address)).User!;
        await site.Accounts().SetApprovedAsync(id, false, adminId, Site.Address);
        await site.Accounts().SetApprovedAsync(id, true, adminId, Site.Address);
        Assert.False(await site.Accounts().SessionIsValidAsync(id, session.SecurityStamp));
    }

    [Fact]
    public async Task A_name_in_use_is_refused_in_any_case()
    {
        (_, string name) = await site.AddUserAsync();
        await site.SetAsync("UserRegistration", "2");
        Assert.Equal(NameInUse, (await site.Accounts().RegisterAsync(Account(name.ToUpperInvariant()), Site.Address)).Error);
        Assert.Empty(site.TakeMails());
    }
}

public class ClosedSiteTests(Site site) : IClassFixture<Site>
{
    [Fact]
    public async Task Registration_is_off_on_a_new_site()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => site.Accounts().RegisterAsync(new("a", "a@example.com", null, null, null, Site.Password), Site.Address));
        Assert.Equal(0, await site.Db.ValueAsync<int>("SELECT COUNT(*) FROM dbo.Users"));
    }

    [Fact]
    public async Task Set_up_makes_one_super_user_and_then_refuses()
    {
        Setup setup = new(site.Db, site.Accounts(), site.Rules);
        Assert.NotNull(await setup.RunAsync("issues.example.com", "owner", "owner@example.com", Site.Password));
        Assert.Equal(PasswordRules.TooCommon, await setup.RunAsync("https://issues.example.com", "owner", "owner@example.com", "qwerty123456"));
        Assert.Null(await setup.RunAsync("https://issues.example.com", "owner", "owner@example.com", Site.Password));
        Assert.Equal("This site already has a super user.", await setup.RunAsync("https://issues.example.com", "second", "second@example.com", Site.Password));
        Assert.NotNull((await site.Accounts().SignInAsync("owner", Site.Password, Site.Address)).User);
        Assert.Equal("https://issues.example.com/account/x", await site.Settings.LinkAsync("account/x"));
        await site.RunAsync("DELETE dbo.UserRoles; DELETE dbo.SecurityLog; DELETE dbo.Users");
    }
}
