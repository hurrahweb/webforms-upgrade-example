using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Data.SqlClient;
using WebFormsUpgrade.Database;
using WebFormsUpgrade.Domain;
using WebFormsUpgrade.Migration;
using Xunit;

namespace WebFormsUpgrade.MigrationTests;

public sealed class CleanDatabase : IAsyncLifetime
{
    private readonly string _keys = Directory.CreateTempSubdirectory("wfu-keys-").FullName;

    public string Old { get; private set; } = "";
    public string New { get; private set; } = "";
    public string Facts { get; private set; } = "";
    public Report Report { get; private set; } = new();
    public Migrator Migrator { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        (string sql, Facts) = await TestServer.SeedAsync();
        string[] databases = await Task.WhenAll(TestServer.CreateOldAsync("clean_old", sql), TestServer.CreateAsync("clean_new"));
        (Old, New) = (databases[0], databases[1]);
        // a write to the old database now fails
        await using (SqlConnection old = await TestServer.OpenAsync(Old))
            await old.ExecuteAsync("ALTER DATABASE CURRENT SET READ_ONLY WITH ROLLBACK IMMEDIATE");
        SqlConnection.ClearAllPools();
        Migrator = new(Old, New, new OldClock(TimeZoneInfo.Utc), SecretText.FromFolder(_keys));
        Report = await Migrator.RunAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (Old != "") await TestServer.DropAsync(Old);
        if (New != "") await TestServer.DropAsync(New);
        Directory.Delete(_keys, true);
    }
}

// these tests only read, except the last ones, which undo what they change
public class CleanDatabaseTests(CleanDatabase databases) : IClassFixture<CleanDatabase>
{
    [Fact]
    public void Every_row_and_value_matches()
    {
        Assert.Empty(databases.Report.Problems);
        Assert.Empty(databases.Report.Differences);
        Assert.True(databases.Report.Committed);
        Assert.Equal(31, databases.Report.Tables.Count(table => table.NewTable != "Users (merged)"));
        Assert.Equal(31, databases.Report.Tables.Single(table => table.NewTable == "Issues").NewRows);
    }

    [Fact]
    public async Task The_new_tables_hold_exactly_the_facts_of_the_test_data()
    {
        JsonNode expected = JsonNode.Parse(databases.Facts)!;
        await using SqlConnection db = await TestServer.OpenAsync(databases.New);
        List<JsonObject> actual = await Facts.ReadAsync(db, DateTime.Parse((string)expected["today"]!));
        Assert.NotEmpty(actual);
        Assert.Equal(expected["facts"]!.AsArray().Select(Facts.Canonical).Order(StringComparer.Ordinal), actual.Select(Facts.Canonical).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task An_old_password_still_works()
    {
        await using SqlConnection db = await TestServer.OpenAsync(databases.New);
        (string hash, string salt) = await db.QuerySingleAsync<(string, string)>("SELECT PasswordHash, OldPasswordSalt FROM Users WHERE UserName = 'dan.wood'");
        Assert.True(OldPasswords.Matches("password", hash, salt));
        Assert.False(OldPasswords.Matches("Password", hash, salt));
    }

    [Fact]
    public async Task The_next_issue_gets_the_next_number()
    {
        await using SqlConnection db = await TestServer.OpenAsync(databases.New);
        await using SqlTransaction transaction = db.BeginTransaction();
        int next = await db.ExecuteScalarAsync<int>("""
            INSERT Issues (ProjectId, Title, Description, CreatedById, UpdatedById) OUTPUT inserted.Id
            SELECT TOP 1 ProjectId, 'x', 'x', CreatedById, UpdatedById FROM Issues
            """, transaction: transaction);
        Assert.Equal(32, next);
    }

    [Fact]
    public async Task A_damaged_value_or_a_missing_row_is_found()
    {
        await using SqlConnection db = await TestServer.OpenAsync(databases.New);
        string text = (await db.ExecuteScalarAsync<string>("SELECT Text FROM Comments WHERE Id = 2"))!;
        await db.ExecuteAsync("UPDATE Comments SET Text = @text WHERE Id = 2", new { text = text + " " });
        Report changed = await databases.Migrator.CompareAsync();
        await db.ExecuteAsync("UPDATE Comments SET Text = @text WHERE Id = 2", new { text });
        Assert.Contains(changed.Differences, difference => difference.StartsWith("Comments.Text: row 2 "));

        (int from, int to, int kind) = await db.QueryFirstAsync<(int, int, int)>("DELETE TOP (1) IssueLinks OUTPUT deleted.FromIssueId, deleted.ToIssueId, deleted.Kind");
        Report missing = await databases.Migrator.CompareAsync();
        await db.ExecuteAsync("INSERT IssueLinks VALUES (@from, @to, @kind)", new { from, to, kind });
        Assert.Contains(missing.Differences, difference => difference.StartsWith("IssueLinks: 2 rows"));

        Assert.Empty((await databases.Migrator.CompareAsync()).Differences);
    }

    [Fact]
    public async Task A_second_run_is_refused()
    {
        Report second = await databases.Migrator.RunAsync();
        Assert.False(second.Committed);
        Assert.Contains(second.Problems, problem => problem.What == "The new database must be empty.");
    }

    [Fact]
    public async Task The_scripts_run_once()
    {
        await using SqlConnection db = await TestServer.OpenAsync(databases.New);
        Assert.Empty(await SchemaUpdater.PendingAsync(db));
        Assert.Equal(5, SchemaUpdater.Scripts.Count);
    }

    [Fact]
    public void Every_old_table_is_handled_once() =>
        Assert.Equal(Checks.OldTables.Order(), Migrator.HandledTables(new Maps(new OldClock(TimeZoneInfo.Utc), SecretText.FromFolder(Path.GetTempPath()))).Order());

    // the lists are in C# and in the check rules, so this test keeps them equal
    [Theory]
    [InlineData("CK_RolePermissions_PermissionId", typeof(Permission), 40)]
    [InlineData("CK_CustomFields_FieldType", typeof(CustomFieldType), 10)]
    [InlineData("CK_CustomFields_DataType", typeof(CustomFieldDataType), 10)]
    [InlineData("CK_IssueLinks_Kind", typeof(IssueLinkKind), 10)]
    [InlineData("CK_Projects_AccessType", typeof(ProjectAccess), 10)]
    [InlineData("CK_Projects_AttachmentStorage", typeof(AttachmentStorage), 10)]
    public async Task A_check_rule_allows_the_same_numbers_as_the_code(string rule, Type list, int top)
    {
        await using SqlConnection db = await TestServer.OpenAsync(databases.New);
        (string definition, string column) = await db.QuerySingleAsync<(string, string)>("""
            SELECT k.definition, c.name FROM sys.check_constraints k JOIN sys.columns c ON c.object_id = k.parent_object_id AND c.column_id = k.parent_column_id
            WHERE k.name = @rule
            """, new { rule });
        IEnumerable<int> allowed = await db.QueryAsync<int>($"SELECT [{column}] FROM (SELECT value AS [{column}] FROM GENERATE_SERIES(-2, {top})) x WHERE {definition}");
        Assert.Equal(Enum.GetValues(list).Cast<object>().Select(Convert.ToInt32).Order(), allowed.Order());
    }

    [Fact]
    public async Task A_check_rule_allows_the_same_names_as_the_code()
    {
        await using SqlConnection db = await TestServer.OpenAsync(databases.New);
        string fields = (await db.ExecuteScalarAsync<string>("SELECT definition FROM sys.check_constraints WHERE name = 'CK_ProjectFields_Field'"))!;
        string queries = (await db.ExecuteScalarAsync<string>("SELECT definition FROM sys.check_constraints WHERE name = 'CK_QueryClauses_Field'"))!;
        Assert.Equal(Enum.GetNames<IssueField>().Order(), Names(fields));
        Assert.Equal(QueryFields.All.Order(), Names(queries).Where(name => name != ""));

        static IEnumerable<string> Names(string definition) => definition.Split('\'').Where((_, i) => i % 2 == 1).Order();
    }
}
