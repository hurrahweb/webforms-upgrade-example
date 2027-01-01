using WebFormsUpgrade.Accounts;
using WebFormsUpgrade.Domain;
using Xunit;
using static WebFormsUpgrade.Accounts.Accounts;

namespace WebFormsUpgrade.AppTests;

public class ProfileTests(Site site) : IClassFixture<Site>
{
    [Fact]
    public async Task A_new_email_address_tells_the_old_one_and_cancels_a_reset_link()
    {
        (Guid id, string name) = await site.AddUserAsync();
        await site.Accounts().SendResetLinkAsync(name, Site.Address);
        string code = site.TakeCode();

        await site.Profiles().SaveDetailsAsync(id, "A", "B", "A B", "new@example.org", Site.Address);
        Assert.Equal($"{name}@example.com", Assert.Single(site.TakeMails()).To);
        Assert.Equal(BadResetLink, await site.Accounts().ResetPasswordAsync(code, "a-better-password-8", Site.Address));
        Assert.Contains("EmailChanged", await site.EventsAsync(id));

        await site.Profiles().SaveDetailsAsync(id, "A", "B", "Other name", "new@example.org", Site.Address);
        Assert.Empty(site.TakeMails());
        Assert.Equal("Other name", (await site.Profiles().GetAsync(id)).DisplayName);
    }

    [Fact]
    public async Task A_person_can_only_follow_projects_that_they_can_see()
    {
        (Guid managerId, _) = await site.AddUserAsync();
        (Guid id, _) = await site.AddUserAsync();
        int open = await site.AddProjectAsync(managerId, ProjectAccess.Public);
        int member = await site.AddProjectAsync(managerId, ProjectAccess.Private);
        int hidden = await site.AddProjectAsync(managerId, ProjectAccess.Private);
        await site.RunAsync("INSERT dbo.ProjectMembers (ProjectId, UserId) VALUES (@member, @id)", new { member, id });

        await site.Profiles().AddProjectsAsync(id, [open, member, hidden]);
        await site.Profiles().AddProjectsAsync(id, [open]);
        Assert.Equal([open, member], await site.Db.QueryAsync<int>("SELECT ProjectId FROM dbo.ProjectSubscriptions WHERE UserId = @id ORDER BY ProjectId", new { id }));
        Assert.DoesNotContain(await site.Profiles().ProjectsAsync(id), project => project.Id == hidden);
        Assert.Contains(await site.Profiles().ProjectsAsync(managerId), project => project.Id == hidden);

        await site.Profiles().RemoveProjectsAsync(id, [open]);
        Assert.Equal([member], (await site.Profiles().ProjectsAsync(id)).Where(project => project.IsNotified).Select(project => project.Id));
    }

    [Fact]
    public async Task Old_security_events_are_deleted()
    {
        (Guid id, string name) = await site.AddUserAsync();
        await site.Accounts().SignInAsync(name, Site.Password, Site.Address);
        Housekeeping housekeeping = new(site.Db, site.Settings, site.Clock, Microsoft.Extensions.Logging.Abstractions.NullLogger<Housekeeping>.Instance);
        site.Clock.Advance(TimeSpan.FromDays(180));
        await housekeeping.CleanAsync();
        Assert.Single(await site.EventsAsync(id));
        site.Clock.Advance(TimeSpan.FromSeconds(1));
        await housekeeping.CleanAsync();
        Assert.Empty(await site.EventsAsync(id));
    }
}
