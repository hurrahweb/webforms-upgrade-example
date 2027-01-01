using System.Data;
using System.Data.Common;
using Dapper;
using Microsoft.Data.SqlClient;
using WebFormsUpgrade.Database;
using WebFormsUpgrade.Domain;

namespace WebFormsUpgrade.Migration;

// copies an old BugNET database into an empty new one. It only reads the old database, and it stores all rows or none
public class Migrator(string oldDatabase, string newDatabase, OldClock clock, SecretText secrets)
{
    private const int MaxRows = 1000;
    private const int MaxBytes = 32_000_000;
    private const string OldMinimumPasswordLength = "7";

    // row counts of these tables go into the report. The rows themselves only where Describe is given
    private static readonly (string Table, string Reason, string? Describe)[] DroppedTables =
    [
        ("Applications", "ASP.NET keeps the name of the site here", "t.ApplicationName"),
        ("Profiles", "ASP.NET profiles. BugNET keeps its own", UserOf("t.UserId")),
        ("Roles", "ASP.NET roles. BugNET keeps its own", "t.RoleName"),
        ("UsersInRoles", "ASP.NET roles. BugNET keeps its own", UserOf("t.UserId")),
        ("UsersOpenAuthAccounts", "sign-in with an outside account is not in the new app", "CONCAT(t.MembershipUserName, ', ', t.ProviderName)"),
        ("UsersOpenAuthData", "sign-in with an outside account is not in the new app", "t.MembershipUserName"),
        ("BugNet_ProjectMailBoxes", "the new app does not read mailboxes", "CONCAT('project ', t.ProjectId, ', ', t.MailBox)"),
        ("BugNet_Languages", "the new app is in English only", null),
        ("BugNet_Permissions", "a fixed list, now in the code", null),
        ("BugNet_ProjectCustomFieldTypes", "a fixed list, now in the code", null),
        ("BugNet_RequiredFieldList", "a fixed list, now in the code", null),
    ];

    private static readonly (string Table, string Match)[] MergedTables = [("Memberships", "x.UserId = t.UserId"), ("BugNet_UserProfiles", "x.UserName = t.UserName")];

    // every old table, for the test that none is forgotten
    public static IEnumerable<string> HandledTables(Maps maps) =>
        [.. maps.All().Select(map => map.OldTable), .. MergedTables.Select(merged => merged.Table), .. DroppedTables.Select(dropped => dropped.Table)];

    // old columns without a place in the new tables, and the rows where they hold something
    private static readonly (string Table, string Column, string HasValue, string Reason)[] DroppedColumns =
    [
        ("Users", "IsAnonymous", "IsAnonymous = 1", "not used by BugNET"),
        ("Memberships", "PasswordQuestion", "PasswordQuestion <> ''", "the old app never asks it"),
        ("Memberships", "PasswordAnswer", "PasswordAnswer <> ''", "the old app never asks for it"),
        ("Memberships", "Comment", "Comment <> ''", "the old app never shows it"),
        ("Memberships", "FailedPasswordAttemptCount", "FailedPasswordAttemptCount > 0", "the count starts again"),
        ("Memberships", "LastLockoutDate", "YEAR(LastLockoutDate) > 1754", "the old app never shows it"),
        ("BugNet_UserProfiles", "PreferredLocale", "PreferredLocale NOT IN ('', 'en-US')", "the new app is in English only"),
        ("BugNet_UserProfiles", "PasswordVerificationToken", "PasswordVerificationToken <> ''", "an open reset link stops working"),
        ("BugNet_Projects", "SvnRepositoryUrl", "SvnRepositoryUrl <> ''", "the new app does not use Subversion"),
    ];

    // the local times that the migration changes to UTC, and the dates that lose a time of day
    private static readonly (string Table, string Column)[] Times =
    [
        ("BugNet_ApplicationLog", "Date"), ("BugNet_IssueAttachments", "DateCreated"), ("BugNet_IssueComments", "DateCreated"),
        ("BugNet_IssueHistory", "DateCreated"), ("BugNet_IssueRevisions", "DateCreated"), ("BugNet_Issues", "DateCreated"),
        ("BugNet_Issues", "LastUpdate"), ("BugNet_IssueVotes", "DateCreated"), ("BugNet_ProjectMilestones", "DateCreated"),
        ("BugNet_Projects", "DateCreated"), ("BugNet_UserProjects", "DateCreated"),
    ];

    private static readonly (string Table, string Column, string Describe)[] Days =
    [
        ("BugNet_Issues", "IssueDueDate", Maps.Issue()), ("BugNet_IssueWorkReports", "WorkDate", $"CONCAT('time entry ', t.IssueWorkReportId, ', ', {Maps.Issue()})"),
        ("BugNet_ProjectMilestones", "MilestoneDueDate", "CONCAT('milestone ', t.MilestoneId, ' ', t.MilestoneName)"),
        ("BugNet_ProjectMilestones", "MilestoneReleaseDate", "CONCAT('milestone ', t.MilestoneId, ' ', t.MilestoneName)"),
    ];

    private static readonly (string What, string Sql)[] RichTexts =
    [
        ("issue descriptions", "SELECT IssueDescription FROM dbo.BugNet_Issues"),
        ("comments", "SELECT Comment FROM dbo.BugNet_IssueComments"),
        ("project descriptions", "SELECT ProjectDescription FROM dbo.BugNet_Projects"),
        ("rich text custom fields", """
            SELECT v.CustomFieldValue FROM dbo.BugNet_ProjectCustomFieldValues v
            JOIN dbo.BugNet_ProjectCustomFields f ON f.CustomFieldId = v.CustomFieldId WHERE f.CustomFieldTypeId = 4
            """),
        ("welcome text", "SELECT SettingValue FROM dbo.BugNet_HostSettings WHERE SettingName = 'WelcomeMessage' AND SettingValue IS NOT NULL"),
    ];

    private readonly IReadOnlyList<Map> _maps = new Maps(clock, secrets).All();

    public async Task<Report> RunAsync()
    {
        Report report = new() { TimeZone = clock.Zone.Id };
        await using SqlConnection old = new(oldDatabase);
        await old.OpenAsync();
        report.Problems.AddRange(await Checks.RunAsync(old));
        if (report.Problems.Count > 0) return report;

        await using SqlConnection target = new(newDatabase);
        await target.OpenAsync();
        await SchemaUpdater.UpdateAsync(target);
        foreach (Map map in _maps)
        {
            if (await target.ExecuteScalarAsync<int>($"SELECT COUNT(*) FROM (SELECT TOP 1 1 AS Found FROM dbo.{map.NewTable}) x") > 0)
                report.Problems.Add(new("The new database must be empty.", [map.NewTable]));
        }
        if (report.Problems.Count > 0) return report;

        await DescribeAsync(old, report);

        await using SqlTransaction transaction = (SqlTransaction)await target.BeginTransactionAsync();
        foreach (Map map in _maps) await CopyAsync(old, target, transaction, map);
        foreach (Map map in _maps.Where(map => map.HasIdentity)) await ContinueIdsAsync(old, target, transaction, map);

        // a bulk copy does not check the links, so check every row now. Afterward SQL Server trusts them
        foreach (Map map in _maps)
            await target.ExecuteAsync($"ALTER TABLE dbo.{map.NewTable} WITH CHECK CHECK CONSTRAINT ALL", transaction: transaction, commandTimeout: 0);

        await VerifyAsync(old, target, transaction, report);
        if (report.Differences.Count > 0) return report;

        // the old minimum is in Web.config, not in the database
        await target.ExecuteAsync("INSERT dbo.Settings (Name, Value) VALUES ('MinimumPasswordLength', @OldMinimumPasswordLength)",
            new { OldMinimumPasswordLength }, transaction);
        await transaction.CommitAsync();
        report.Committed = true;
        return report;
    }

    // compares both databases again, for example before the owner turns the old app off
    public async Task<Report> CompareAsync()
    {
        Report report = new() { TimeZone = clock.Zone.Id };
        await using SqlConnection old = new(oldDatabase);
        await using SqlConnection target = new(newDatabase);
        await old.OpenAsync();
        await target.OpenAsync();
        await VerifyAsync(old, target, null, report);
        return report;
    }

    private static async Task CopyAsync(SqlConnection old, SqlConnection target, SqlTransaction transaction, Map map)
    {
        using DataTable rows = new();
        // the types come from the new table, so that no value is converted on the way
        await using (DbDataReader empty = await target.ExecuteReaderAsync(
            $"SELECT {Names(map)} FROM dbo.{map.NewTable} WHERE 1 = 0", transaction: transaction))
        {
            foreach (DbColumn column in await empty.GetColumnSchemaAsync()) rows.Columns.Add(column.ColumnName, column.DataType!);
        }

        using SqlBulkCopy copy = new(target, SqlBulkCopyOptions.KeepIdentity | SqlBulkCopyOptions.KeepNulls, transaction)
        {
            DestinationTableName = $"dbo.{map.NewTable}",
            BulkCopyTimeout = 0,
        };
        foreach (Column column in map.Columns) copy.ColumnMappings.Add(column.Name, column.Name);

        long bytes = 0;
        await using SqlDataReader reader = await ReadAsync(old, map.Source, null);
        OldRow row = new(reader);
        while (await reader.ReadAsync())
        {
            object?[] values = [.. map.Columns.Select(column => column.Make(row))];
            rows.Rows.Add([.. values.Select(value => value ?? DBNull.Value)]);
            bytes += values.Sum(value => value switch { byte[] content => content.Length, string text => text.Length * 2L, _ => 16 });
            if (rows.Rows.Count >= MaxRows || bytes >= MaxBytes) await FlushAsync();
        }
        if (rows.Rows.Count > 0) await FlushAsync();

        async Task FlushAsync()
        {
            await copy.WriteToServerAsync(rows);
            rows.Clear();
            bytes = 0;
        }
    }

    // the next new row gets the number it would get in the old app, so that a number from an old email is never used again
    private static async Task ContinueIdsAsync(SqlConnection old, SqlConnection target, SqlTransaction transaction, Map map)
    {
        long next = await old.ExecuteScalarAsync<long>($"""
            SELECT CONVERT(bigint, IDENT_CURRENT('dbo.{map.OldTable}'))
                + CASE WHEN (SELECT last_value FROM sys.identity_columns WHERE object_id = OBJECT_ID('dbo.{map.OldTable}')) IS NULL THEN 0 ELSE 1 END
            """);
        // in a table that never had a row, the next number is the seed itself
        bool hasRows = await target.ExecuteScalarAsync<int?>($"SELECT TOP 1 1 FROM dbo.{map.NewTable}", transaction: transaction) is not null;
        await target.ExecuteAsync($"DBCC CHECKIDENT ('dbo.{map.NewTable}', RESEED, {(hasRows ? next - 1 : next)}) WITH NO_INFOMSGS", transaction: transaction);
    }

    private async Task VerifyAsync(SqlConnection old, SqlConnection target, SqlTransaction? transaction, Report report)
    {
        foreach (Map map in _maps)
        {
            long oldRows = await CountAsync(old, map.OldTable);
            long dropped = 0;
            foreach (Drop drop in map.Drops)
                dropped += await old.ExecuteScalarAsync<long>($"SELECT COUNT_BIG(*) FROM dbo.{map.OldTable} t WHERE {drop.Where}", commandTimeout: 0);

            long compared = await CompareRowsAsync(old, target, transaction, map, report);
            // the migration adds one setting of its own after the copy
            long newRows = await target.ExecuteScalarAsync<long>($"SELECT COUNT_BIG(*) FROM dbo.{map.NewTable}{NotOurs(map)}", transaction: transaction);
            report.Tables.Add(new(map.OldTable, map.NewTable, oldRows, dropped, newRows));
            long expected = (oldRows - dropped) * map.RowsPerOldRow;
            if (newRows != expected || compared != expected)
                report.AddDifference($"{map.NewTable}: {newRows} rows, {compared} compared, expected {expected}");
        }
        foreach ((string table, string match) in MergedTables)
        {
            long oldRows = await CountAsync(old, table);
            long merged = await old.ExecuteScalarAsync<long>($"SELECT COUNT_BIG(*) FROM dbo.Users t JOIN dbo.{table} x ON {match}");
            long without = await old.ExecuteScalarAsync<long>($"SELECT COUNT_BIG(*) FROM dbo.{table} x WHERE NOT EXISTS (SELECT 1 FROM dbo.Users t WHERE {match})");
            report.Tables.Add(new(table, "Users (merged)", oldRows, without, merged));
            if (merged + without != oldRows) report.AddDifference($"{table}: {merged} rows merged into Users, expected {oldRows - without}");
        }
        string[] untrusted = [.. await target.QueryAsync<string>("""
            SELECT name FROM sys.foreign_keys WHERE is_not_trusted = 1 UNION ALL SELECT name FROM sys.check_constraints WHERE is_not_trusted = 1
            """, transaction: transaction)];
        foreach (string name in untrusted) report.AddDifference($"{name}: SQL Server has not checked every row");
    }

    // reads both databases in the same order and compares every column of every row
    private static async Task<long> CompareRowsAsync(SqlConnection old, SqlConnection target, SqlTransaction? transaction, Map map, Report report)
    {
        long count = 0;
        await using SqlDataReader oldReader = await ReadAsync(old, map.Source, null);
        await using SqlDataReader newReader = await ReadAsync(target, $"SELECT {Names(map)} FROM dbo.{map.NewTable}{NotOurs(map)} ORDER BY {map.NewKey}", transaction);
        OldRow row = new(oldReader);
        while (await oldReader.ReadAsync())
        {
            if (!await newReader.ReadAsync()) break;
            count++;
            for (int i = 0; i < map.Columns.Length; i++)
            {
                Column column = map.Columns[i];
                object? value = newReader[i] is DBNull ? null : newReader[i];
                bool matches = column.Matches?.Invoke(row, value) ?? Same(column.Make(row), value);
                if (!matches) report.AddDifference($"{map.NewTable}.{column.Name}: row {count} ({map.NewKey}) does not match the old value");
            }
        }
        return count;
    }

    private static bool Same(object? left, object? right) =>
        left is byte[] a && right is byte[] b ? a.AsSpan().SequenceEqual(b) : Equals(left, right);

    private async Task DescribeAsync(SqlConnection old, Report report)
    {
        report.OldVersion = await old.ExecuteScalarAsync<string?>("SELECT SettingValue FROM dbo.BugNet_HostSettings WHERE SettingName = 'Version'") ?? "";

        foreach ((string table, string reason, string? describe) in DroppedTables)
        {
            long count = await CountAsync(old, table);
            report.DroppedTables.Add(new(table, count, reason));
            if (describe is not null) await ListAsync($"Not copied from {table}: {reason}", $"SELECT CONVERT(nvarchar(max), {describe}) FROM dbo.{table} t");
        }
        foreach ((string table, string column, string hasValue, string reason) in DroppedColumns)
        {
            long count = await old.ExecuteScalarAsync<long>($"SELECT COUNT_BIG(*) FROM dbo.{table} WHERE {hasValue}");
            if (count > 0) report.Notes.Add($"{table}.{column} is not copied ({reason}). {count} rows hold a value.");
        }
        foreach (Map map in _maps)
        {
            foreach (Drop drop in map.Drops)
                await ListAsync($"Not copied from {map.OldTable}: {drop.Reason}", $"SELECT {drop.Describe} FROM dbo.{map.OldTable} t WHERE {drop.Where} ORDER BY 1");
            foreach (Link link in map.Links)
            {
                // 0 is the old way to say "none"
                await ListAsync($"Changed to none in {map.OldTable}.{link.Column}: the row it points at does not exist", $"""
                    SELECT CONCAT({link.Describe}, ', old value ', t.{link.Column}) FROM dbo.{map.OldTable} t
                    WHERE t.{link.Column} IS NOT NULL AND CONVERT(varchar(36), t.{link.Column}) NOT IN ('0', '-1') AND NOT {Map.Exists(link)}
                    """);
            }
        }
        foreach ((string table, string column, string describe) in Days)
        {
            await ListAsync($"Time of day removed from {table}.{column}", $"""
                SELECT CONCAT({describe}, ', ', CONVERT(varchar(19), t.{column}, 120)) FROM dbo.{table} t
                WHERE t.{column} <> DATEADD(day, DATEDIFF(day, 0, t.{column}), 0)
                """);
        }
        await ListAsync("Not copied from BugNet_UserProfiles: no user has this name",
            "SELECT p.UserName FROM dbo.BugNet_UserProfiles p WHERE NOT EXISTS (SELECT 1 FROM dbo.Users u WHERE u.UserName = p.UserName)");
        await ListAsync("Users without a profile, copied with default values",
            "SELECT u.UserName FROM dbo.Users u WHERE NOT EXISTS (SELECT 1 FROM dbo.BugNet_UserProfiles p WHERE p.UserName = u.UserName)");
        await ListAsync("Users without a password, copied as not approved",
            "SELECT u.UserName FROM dbo.Users u WHERE NOT EXISTS (SELECT 1 FROM dbo.Memberships m WHERE m.UserId = u.UserId)");
        await ListAsync("Encrypted passwords cannot be read. These people must reset their password",
            "SELECT u.UserName FROM dbo.Memberships m JOIN dbo.Users u ON u.UserId = m.UserId WHERE m.PasswordFormat = 2");
        await ListAsync("Locked accounts, which stay locked until a super user unlocks them",
            "SELECT u.UserName FROM dbo.Memberships m JOIN dbo.Users u ON u.UserId = m.UserId WHERE m.IsLockedOut = 1");

        int ambiguous = 0;
        foreach ((string table, string column) in Times)
        {
            await using SqlDataReader reader = await ReadAsync(old, $"SELECT [{column}] FROM dbo.{table}", null);
            while (await reader.ReadAsync()) if (clock.IsAmbiguous(reader.GetDateTime(0))) ambiguous++;
        }
        if (ambiguous > 0) report.Notes.Add($"{ambiguous} times are in the hour that happens twice in autumn. They count as standard time, so they can be one hour off.");

        foreach ((string what, string sql) in RichTexts)
        {
            int changed = 0;
            await using SqlDataReader reader = await ReadAsync(old, sql, null);
            while (await reader.ReadAsync()) if (RichText.HasUnsafeParts(reader.GetString(0))) changed++;
            if (changed > 0) report.Notes.Add($"{changed} {what} hold HTML that the new app does not show. The stored text is unchanged.");
        }

        report.Warnings.Add($"The minimum password length is {OldMinimumPasswordLength}, as in the old app. A new install uses {SettingDefaults.Values["MinimumPasswordLength"]}. Raise it in the settings.");
        var admin = await old.QueryFirstOrDefaultAsync<(string Password, int Format, string Salt)>("""
            SELECT m.Password, m.PasswordFormat, m.PasswordSalt FROM dbo.Memberships m JOIN dbo.Users u ON u.UserId = m.UserId WHERE u.UserName = 'Admin'
            """);
        if (admin.Format == 1 && OldPasswords.Matches("password", admin.Password ?? "", admin.Salt) || admin.Format == 0 && admin.Password == "password")
            report.Warnings.Add("The user Admin still has the password from the old manual. Change it before the site is open to others.");
        string welcome = await old.ExecuteScalarAsync<string?>("SELECT SettingValue FROM dbo.BugNet_HostSettings WHERE SettingName = 'WelcomeMessage'") ?? "";
        if (welcome.Contains("Password: password", StringComparison.OrdinalIgnoreCase))
            report.Warnings.Add("The welcome text on the home page still shows the first user name and password of the old app. Change the text.");

        async Task ListAsync(string title, string sql)
        {
            string[] rows = [.. await old.QueryAsync<string>(sql, commandTimeout: 0)];
            if (rows.Length > 0) report.Lists.Add(new(title, rows));
        }
    }

    private static string NotOurs(Map map) => map.NewTable == "Settings" ? " WHERE Name <> 'MinimumPasswordLength'" : "";

    private static string Names(Map map) => string.Join(", ", map.Columns.Select(column => column.Name));

    private static string UserOf(string id) => $"(SELECT u.UserName FROM dbo.Users u WHERE u.UserId = {id})";

    private static Task<long> CountAsync(SqlConnection connection, string table) =>
        connection.ExecuteScalarAsync<long>($"SELECT COUNT_BIG(*) FROM dbo.{table}", commandTimeout: 0);

    private static async Task<SqlDataReader> ReadAsync(SqlConnection connection, string sql, SqlTransaction? transaction)
    {
        await using SqlCommand command = new(sql, connection, transaction) { CommandTimeout = 0 };
        return await command.ExecuteReaderAsync();
    }
}
