using Dapper;
using Microsoft.Data.SqlClient;
using WebFormsUpgrade.Domain;
using WebFormsUpgrade.Migration;
using Xunit;

namespace WebFormsUpgrade.MigrationTests;

// an old database with the faults that years of use can leave, on a server in New York
public sealed class DirtyDatabase : IAsyncLifetime
{
    private const string Ghost = "00000000-0000-4000-8000-00000000dead";
    private const string Dan = "(SELECT UserId FROM Users WHERE UserName = 'dan.wood')";

    private const string Stoppers = $"""
        ALTER TABLE BugNet_IssueComments NOCHECK CONSTRAINT ALL;
        INSERT BugNet_IssueComments (IssueId, Comment, UserId, DateCreated) VALUES (1, 'from nobody', '{Ghost}', '2026-01-05');
        INSERT BugNet_ProjectCustomFieldValues (IssueId, CustomFieldId, CustomFieldValue) SELECT TOP 1 IssueId, CustomFieldId, 'other' FROM BugNet_ProjectCustomFieldValues ORDER BY IssueId, CustomFieldId;
        INSERT BugNet_QueryClauses (QueryId, BooleanOperator, FieldName, ComparisonOperator, FieldValue, DataType) VALUES (1, 'AND', 'NoSuchField', '=', '1', 8);
        """;

    private const string Solved = $"""
        DELETE BugNet_IssueComments WHERE UserId = '{Ghost}';
        DELETE BugNet_ProjectCustomFieldValues WHERE CustomFieldValue = 'other';
        DELETE BugNet_QueryClauses WHERE FieldName = 'NoSuchField';
        """;

    private const string Faults = $"""
        INSERT BugNet_IssueVotes (IssueId, UserId, DateCreated) VALUES (20, {Dan}, '2026-03-02'), (20, {Dan}, '2026-03-01');
        INSERT BugNet_IssueNotifications (IssueId, UserId) VALUES (20, {Dan}), (20, {Dan});
        INSERT BugNet_ProjectNotifications (ProjectId, UserId) VALUES (3, {Dan}), (3, {Dan});
        INSERT BugNet_ProjectCustomFieldValues (IssueId, CustomFieldId, CustomFieldValue) SELECT TOP 1 IssueId, CustomFieldId, CustomFieldValue FROM BugNet_ProjectCustomFieldValues ORDER BY IssueId, CustomFieldId;
        UPDATE BugNet_DefaultValues SET IssuePriorityId = 9999 WHERE ProjectId = 1;
        UPDATE BugNet_ProjectCategories SET ParentCategoryId = 8888 WHERE CategoryId = 2;
        UPDATE BugNet_IssueWorkReports SET IssueCommentId = 7777, WorkDate = '2026-06-01T13:30:00' WHERE IssueWorkReportId = 1;
        UPDATE BugNet_Issues SET IssueDueDate = '2026-06-02T08:15:00', DateCreated = '2026-07-04T12:00:00', LastUpdate = '2026-01-04T12:00:00.123' WHERE IssueId = 1;
        UPDATE BugNet_Issues SET DateCreated = '2026-11-01T01:30:00', LastUpdate = '2026-03-08T02:30:00' WHERE IssueId = 2;
        INSERT BugNet_QueryClauses (QueryId, BooleanOperator, FieldName, ComparisonOperator, FieldValue, DataType, CustomFieldId) VALUES (1, 'AND', 'Gone', '=', 'x', 12, 6666);
        INSERT BugNet_QueryClauses (QueryId, BooleanOperator, FieldName, ComparisonOperator, FieldValue, DataType) VALUES (1, ')', '', '', '', 12);
        INSERT BugNet_UserProfiles (UserName, LastUpdate, ReceiveEmailNotifications) VALUES ('nobody.here', '2026-01-01', 1);
        DELETE BugNet_UserProfiles WHERE UserName = 'nina.cole';
        UPDATE Memberships SET PasswordFormat = 0, Password = 'plain text 1' WHERE UserId = (SELECT UserId FROM Users WHERE UserName = 'tom.reed');
        UPDATE Memberships SET PasswordFormat = 2, Password = 'AAAA' WHERE UserId = (SELECT UserId FROM Users WHERE UserName = 'rosa.king');
        UPDATE Users SET UserName = 'Admin' WHERE UserName = 'grace.hill'; UPDATE BugNet_UserProfiles SET UserName = 'Admin' WHERE UserName = 'grace.hill';
        UPDATE BugNet_HostSettings SET SettingValue = 'mail-secret' WHERE SettingName = 'SMTPPassword';
        UPDATE BugNet_HostSettings SET SettingValue = 'pop-secret' WHERE SettingName = 'Pop3Password';
        INSERT BugNet_ProjectMailBoxes (MailBox, ProjectId) VALUES ('store@example.com', 1);
        UPDATE BugNet_IssueComments SET Comment = '<p onclick="x()">a</p><script>alert(1)</script>' WHERE IssueCommentId = 1;
        UPDATE BugNet_IssueAttachments SET Attachment = NULL, FileName = 'my.report.0f8fad5b-d9cb-469f-a165-70867728950e.png' WHERE IssueAttachmentId = 1;
        INSERT BugNet_ApplicationLog ([Date], Thread, [Level], Logger, [User], [Message]) VALUES ('2026-01-05T10:00:00', '1', 'ERROR', 'Test', '', 'x');
        DELETE BugNet_IssueHistory; DELETE BugNet_Issues WHERE IssueId = (SELECT MAX(IssueId) FROM BugNet_Issues);
        """;

    private readonly string _keys = Directory.CreateTempSubdirectory("wfu-keys-").FullName;

    public string Old { get; private set; } = "";
    public string New { get; private set; } = "";
    public Report Stopped { get; private set; } = new();
    public int TablesAfterStop { get; private set; }
    public Report Report { get; private set; } = new();
    public SecretText Secrets { get; private set; } = null!;
    public int LastOldHistoryId { get; private set; }

    public async ValueTask InitializeAsync()
    {
        (string sql, _) = await TestServer.SeedAsync();
        string[] databases = await Task.WhenAll(TestServer.CreateOldAsync("dirty_old", sql), TestServer.CreateAsync("dirty_new"));
        (Old, New) = (databases[0], databases[1]);
        Secrets = SecretText.FromFolder(_keys);
        Migrator migrator = new(Old, New, new OldClock(TimeZoneInfo.FindSystemTimeZoneById("America/New_York")), Secrets);

        await using SqlConnection old = await TestServer.OpenAsync(Old);
        await using SqlConnection target = await TestServer.OpenAsync(New);
        LastOldHistoryId = await old.ExecuteScalarAsync<int>("SELECT MAX(IssueHistoryId) FROM BugNet_IssueHistory");
        await old.ExecuteAsync(Faults);
        await old.ExecuteAsync(Stoppers);
        Stopped = await migrator.RunAsync();
        TablesAfterStop = await target.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped = 0");
        await old.ExecuteAsync(Solved);
        Report = await migrator.RunAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (Old != "") await TestServer.DropAsync(Old);
        if (New != "") await TestServer.DropAsync(New);
        Directory.Delete(_keys, true);
    }
}

public class DirtyDatabaseTests(DirtyDatabase databases) : IClassFixture<DirtyDatabase>
{
    [Fact]
    public void Problems_stop_it_before_it_copies_anything()
    {
        Assert.Equal(3, databases.Stopped.Problems.Count);
        Assert.Contains(databases.Stopped.Problems, problem => problem.What.StartsWith("BugNet_IssueComments.UserId"));
        Assert.Contains(databases.Stopped.Problems, problem => problem.What.StartsWith("Two different values"));
        Assert.Contains(databases.Stopped.Problems, problem => problem.What.StartsWith("A saved query uses a field"));
        Assert.Equal(0, databases.TablesAfterStop);
    }

    [Fact]
    public void It_finishes_when_the_problems_are_solved()
    {
        Assert.Empty(databases.Report.Problems);
        Assert.Empty(databases.Report.Differences);
        Assert.True(databases.Report.Committed);
    }

    [Theory]
    [InlineData("BugNet_IssueVotes", 1)]
    [InlineData("BugNet_IssueNotifications", 1)]
    [InlineData("BugNet_ProjectNotifications", 1)]
    [InlineData("BugNet_ProjectCustomFieldValues", 1)]
    [InlineData("BugNet_QueryClauses", 1)]
    [InlineData("BugNet_UserProfiles", 1)]
    public void Each_row_that_is_not_copied_is_counted_and_listed(string table, int rows)
    {
        Assert.Equal(rows, databases.Report.Tables.Single(count => count.OldTable == table).NotCopied);
        Assert.Single(databases.Report.Lists.Single(list => list.Title.StartsWith($"Not copied from {table}:")).Rows);
    }

    [Theory]
    [InlineData("BugNet_DefaultValues.IssuePriorityId", "defaults of project 1, old value 9999")]
    [InlineData("BugNet_ProjectCategories.ParentCategoryId", "category 2 Search, old value 8888")]
    [InlineData("BugNet_IssueWorkReports.IssueCommentId", "time entry 1, issue 1, old value 7777")]
    public void Each_link_that_becomes_none_is_listed(string column, string row) =>
        Assert.Equal([row], databases.Report.Lists.Single(list => list.Title.StartsWith($"Changed to none in {column}:")).Rows);

    [Fact]
    public async Task The_oldest_vote_stays() =>
        Assert.Equal(new DateTime(2026, 3, 1, 5, 0, 0), await ValueAsync<DateTime>("SELECT v.CreatedAt FROM IssueVotes v JOIN Users u ON u.Id = v.UserId WHERE IssueId = 20 AND UserName = 'dan.wood'"));

    [Fact]
    public async Task Times_become_utc_in_summer_and_winter()
    {
        Assert.Equal(new DateTime(2026, 7, 4, 16, 0, 0), await ValueAsync<DateTime>("SELECT CreatedAt FROM Issues WHERE Id = 1"));
        Assert.Equal(new DateTime(2026, 1, 4, 17, 0, 0, 123), await ValueAsync<DateTime>("SELECT UpdatedAt FROM Issues WHERE Id = 1"));
        // the hour that happens twice, and the hour that does not exist
        Assert.Equal(new DateTime(2026, 11, 1, 6, 30, 0), await ValueAsync<DateTime>("SELECT CreatedAt FROM Issues WHERE Id = 2"));
        Assert.Equal(new DateTime(2026, 3, 8, 7, 30, 0), await ValueAsync<DateTime>("SELECT UpdatedAt FROM Issues WHERE Id = 2"));
        Assert.Contains(databases.Report.Notes, note => note.StartsWith("1 times are in the hour that happens twice"));
    }

    [Fact]
    public async Task A_date_keeps_its_day_and_the_removed_time_is_listed()
    {
        Assert.Equal(new DateTime(2026, 6, 2), await ValueAsync<DateTime>("SELECT DueDate FROM Issues WHERE Id = 1"));
        Assert.Contains("issue 1, 2026-06-02 08:15:00", databases.Report.Lists.Single(list => list.Title == "Time of day removed from BugNet_Issues.IssueDueDate").Rows);
    }

    [Fact]
    public async Task Passwords_are_never_stored_as_text()
    {
        string tom = await ValueAsync<string>("SELECT PasswordHash FROM Users WHERE UserName = 'tom.reed'");
        Assert.DoesNotContain("plain text", tom);
        Assert.True(tom.Length > 60);
        Assert.Null(await ValueAsync<string?>("SELECT PasswordHash FROM Users WHERE UserName = 'rosa.king'"));
        Assert.Contains(databases.Report.Lists, list => list.Title.StartsWith("Encrypted passwords") && list.Rows is ["rosa.king"]);
    }

    [Fact]
    public async Task Secrets_are_encrypted_and_never_in_the_report()
    {
        string stored = await ValueAsync<string>("SELECT Value FROM Settings WHERE Name = 'SMTPPassword'");
        Assert.DoesNotContain("mail-secret", stored);
        Assert.Equal("mail-secret", databases.Secrets.Decrypt(stored));
        string report = databases.Report.ToMarkdown();
        Assert.DoesNotContain("-secret", report);
        Assert.Contains("Pop3Password = (hidden)", report);
        Assert.Contains("store@example.com", report);
        Assert.Equal(0, await ValueAsync<int>("SELECT COUNT(*) FROM Settings WHERE Name LIKE 'Pop3%'"));
    }

    [Fact]
    public async Task A_file_on_disk_keeps_its_name_there_and_shows_a_short_one()
    {
        Assert.Equal("my.report.png", await ValueAsync<string>("SELECT Name FROM Attachments WHERE Id = 1"));
        Assert.Equal("my.report.0f8fad5b-d9cb-469f-a165-70867728950e.png", await ValueAsync<string>("SELECT DiskName FROM Attachments WHERE Id = 1"));
    }

    [Theory]
    [InlineData("notes.0f8fad5b-d9cb-469f-a165-70867728950e.txt", "notes.txt")]
    [InlineData("README.0f8fad5b-d9cb-469f-a165-70867728950e", "README")]
    [InlineData("a file name that is longer than thirty six characters.txt", "a file name that is longer than thirty six characters.txt")]
    public void The_shown_name_has_no_id(string disk, string shown) => Assert.Equal(shown, Maps.ShownName(disk));

    [Fact]
    public async Task Unsafe_html_is_counted_and_the_original_stays()
    {
        Assert.Contains(databases.Report.Notes, note => note.StartsWith("1 comments hold HTML"));
        Assert.Contains("<script>", await ValueAsync<string>("SELECT Text FROM Comments WHERE Id = 1"));
        Assert.Equal("<p>a</p>", RichText.Clean("<p onclick=\"x()\">a</p><script>alert(1)</script>"));
    }

    [Fact]
    public void The_owner_is_warned_about_the_old_first_login()
    {
        Assert.Contains(databases.Report.Warnings, warning => warning.StartsWith("The user Admin still has the password"));
        Assert.Contains(databases.Report.Warnings, warning => warning.StartsWith("The welcome text"));
        Assert.Contains(databases.Report.Warnings, warning => warning.StartsWith("The minimum password length is 7"));
    }

    [Fact]
    public async Task A_number_of_a_deleted_row_is_never_used_again()
    {
        await using SqlConnection db = await TestServer.OpenAsync(databases.New);
        await using SqlTransaction transaction = db.BeginTransaction();
        Assert.Equal(32, await db.ExecuteScalarAsync<int>("""
            INSERT Issues (ProjectId, Title, Description, CreatedById, UpdatedById) OUTPUT inserted.Id
            SELECT TOP 1 ProjectId, 'x', 'x', CreatedById, UpdatedById FROM Issues
            """, transaction: transaction));
        // this table is empty now, and it had rows before
        Assert.Equal(databases.LastOldHistoryId + 1, await db.ExecuteScalarAsync<int>("""
            INSERT IssueHistory (IssueId, UserId, Field, OldValue, NewValue) OUTPUT inserted.Id SELECT TOP 1 Id, CreatedById, '', '', '' FROM Issues
            """, transaction: transaction));
    }

    private async Task<T> ValueAsync<T>(string sql)
    {
        await using SqlConnection db = await TestServer.OpenAsync(databases.New);
        return (await db.ExecuteScalarAsync<T>(sql))!;
    }
}
