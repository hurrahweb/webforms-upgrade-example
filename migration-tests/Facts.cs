using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Dapper;
using Microsoft.Data.SqlClient;

namespace WebFormsUpgrade.MigrationTests;

// reads the new tables and says what they hold in the words of vocabulary/catalog.ts. It shares no code with the migration
public static class Facts
{
    private static readonly string[] DataTypes = ["String", "Integer", "Double", "Date", "Currency"];
    private static readonly string[] FieldTypes = ["", "Text", "Drop Down List", "Date", "Rich Text", "Yes / No", "User List"];
    private static readonly string[] Storages = ["None", "File system", "Database"];

    private static readonly Dictionary<int, string> Permissions = new()
    {
        [1] = "Close issues",
        [2] = "Add issues",
        [3] = "Assign issues",
        [4] = "Edit issues",
        [5] = "Subscribe issues",
        [6] = "Delete issues",
        [7] = "Add comments",
        [8] = "Edit comments",
        [9] = "Delete comments",
        [10] = "Add attachments",
        [11] = "Delete attachments",
        [12] = "Add related issues",
        [13] = "Delete related issues",
        [14] = "Re-open issues",
        [15] = "Edit own comments",
        [16] = "Edit issue descriptions",
        [17] = "Edit issue titles",
        [18] = "Edit project",
        [19] = "Add time entries",
        [20] = "Delete time entries",
        [21] = "Create project",
        [22] = "Add queries",
        [23] = "Delete queries",
        [24] = "Clone project",
        [25] = "Add sub issues",
        [26] = "Delete sub issues",
        [27] = "Add parent issues",
        [28] = "Delete parent issues",
        [29] = "Delete project",
        [31] = "Change issue status",
        [32] = "Edit queries",
    };

    private static readonly Dictionary<string, string> Comparisons = new()
    {
        ["="] = "EQUALS",
        ["<>"] = "NOT EQUALS",
        ["LIKE"] = "LIKE",
        [">"] = "GREATER THAN",
        [">="] = "GREATER THAN EQUALS",
        ["<"] = "LESS THAN",
        ["<="] = "LESS THAN EQUALS",
    };

    private static readonly Dictionary<string, string> FieldNames = new()
    {
        ["Status"] = "Status",
        ["Owner"] = "Owned by",
        ["Priority"] = "Priority",
        ["AffectedMilestone"] = "Affected milestone",
        ["AssignedTo"] = "Assigned to",
        ["Private"] = "Private",
        ["Category"] = "Category",
        ["DueDate"] = "Due date",
        ["Type"] = "Type",
        ["Progress"] = "Percent complete",
        ["Milestone"] = "Milestone",
        ["Estimation"] = "Estimation",
        ["Resolution"] = "Resolution",
    };

    public static async Task<List<JsonObject>> ReadAsync(SqlConnection db, DateTime today)
    {
        List<JsonObject> facts = [];
        JsonNode? Day(object? value) => value is DateTime day ? new JsonObject { ["days"] = (int)(day.Date - today).TotalDays } : null;

        // the column aliases are the names of the facts
        async Task AddAsync(string fact, string sql, Action<JsonObject, IDictionary<string, object?>>? more = null)
        {
            foreach (IDictionary<string, object?> row in (await db.QueryAsync(sql)).Cast<IDictionary<string, object?>>())
            {
                JsonObject result = new() { ["fact"] = fact };
                foreach ((string name, object? value) in row.Where(pair => !pair.Key.StartsWith('_')))
                    result[name] = value switch
                    {
                        null => null,
                        DateTime => Day(value),
                        bool flag => flag,
                        int number => number,
                        decimal number => (double)number,
                        string text => text,
                        _ => throw new InvalidOperationException(value.GetType().Name),
                    };
                more?.Invoke(result, row);
                facts.Add(result);
            }
        }

        static JsonArray List(IEnumerable<string> values) => [.. values.Order(StringComparer.Ordinal).Select(value => (JsonNode)value)];

        await AddAsync("user", """
            SELECT UserName AS username, FirstName AS [first name], LastName AS [last name], DisplayName AS [display name], Email AS email, IsApproved AS authorized,
                CAST(CASE WHEN LockedUntil > SYSUTCDATETIME() THEN 1 ELSE 0 END AS bit) AS [locked out],
                CAST(CASE WHEN EXISTS (SELECT 1 FROM UserRoles ur JOIN Roles r ON r.Id = ur.RoleId WHERE ur.UserId = u.Id AND r.ProjectId IS NULL) THEN 1 ELSE 0 END AS bit) AS [super user],
                WantsEmail AS [wants email], IssuePageSize AS [issue page size]
            FROM Users u WHERE DeletedAt IS NULL
            """);
        await AddAsync("project", """
            SELECT p.Name AS name, p.Code AS code, p.Description AS description, u.UserName AS manager, p.AccessType AS _access, p.IsDisabled AS disabled,
                p.AllowsAttachments AS [allows attachments], p.AttachmentStorage AS _storage, p.AllowsVoting AS [allows voting],
                CAST(CASE WHEN p.ImageContent IS NULL THEN 0 ELSE 1 END AS bit) AS [has image]
            FROM Projects p JOIN Users u ON u.Id = p.ManagerId
            """, (fact, row) =>
        {
            fact["access type"] = row["_access"] is 1 ? "Public" : "Private";
            fact["attachment storage"] = Storages[(int)row["_storage"]!];
        });

        ILookup<(int, Guid), string> memberRoles = (await db.QueryAsync<(int, Guid, string)>(
            "SELECT r.ProjectId, ur.UserId, r.Name FROM UserRoles ur JOIN Roles r ON r.Id = ur.RoleId WHERE r.ProjectId IS NOT NULL"))
            .ToLookup(row => (row.Item1, row.Item2), row => row.Item3);
        await AddAsync("member", """
            SELECT p.Name AS project, u.UserName AS [user], p.Id AS _project, u.Id AS _user
            FROM ProjectMembers m JOIN Projects p ON p.Id = m.ProjectId JOIN Users u ON u.Id = m.UserId
            """, (fact, row) => fact["roles"] = List(memberRoles[((int)row["_project"]!, (Guid)row["_user"]!)]));

        ILookup<int, string> granted = (await db.QueryAsync<(int, int)>("SELECT RoleId, PermissionId FROM RolePermissions"))
            .ToLookup(row => row.Item1, row => Permissions[row.Item2]);
        await AddAsync("role", """
            SELECT p.Name AS project, r.Name AS name, r.Description AS description, r.IsAutoAssigned AS [auto assigned], r.Id AS _id
            FROM Roles r JOIN Projects p ON p.Id = r.ProjectId
            """, (fact, row) => fact["permissions"] = List(granted[(int)row["_id"]!]));

        await AddAsync("category", """
            SELECT p.Name AS project, c.Name AS name, parent.Name AS parent, c.IsDisabled AS disabled
            FROM Categories c JOIN Projects p ON p.Id = c.ProjectId LEFT JOIN Categories parent ON parent.Id = c.ParentId
            """);
        await AddAsync("status", "SELECT p.Name AS project, s.Name AS name, s.SortOrder AS [order], s.IsClosed AS closed FROM Statuses s JOIN Projects p ON p.Id = s.ProjectId");
        foreach ((string fact, string table) in new[] { ("priority", "Priorities"), ("issue type", "IssueTypes"), ("resolution", "Resolutions") })
            await AddAsync(fact, $"SELECT p.Name AS project, s.Name AS name, s.SortOrder AS [order] FROM {table} s JOIN Projects p ON p.Id = s.ProjectId");
        await AddAsync("milestone", """
            SELECT p.Name AS project, m.Name AS name, m.SortOrder AS [order], m.DueDate AS due, m.ReleaseDate AS released, m.IsCompleted AS completed, m.Notes AS notes
            FROM Milestones m JOIN Projects p ON p.Id = m.ProjectId
            """);

        ILookup<int, string> options = (await db.QueryAsync<(int, string)>("SELECT CustomFieldId, Value FROM CustomFieldOptions ORDER BY SortOrder"))
            .ToLookup(row => row.Item1, row => row.Item2);
        await AddAsync("custom field", """
            SELECT p.Name AS project, f.Name AS name, f.FieldType AS _type, f.DataType AS _data, f.IsRequired AS required, f.Id AS _id
            FROM CustomFields f JOIN Projects p ON p.Id = f.ProjectId
            """, (fact, row) =>
        {
            fact["type"] = FieldTypes[(int)row["_type"]!];
            fact["data type"] = DataTypes[(int)row["_data"]!];
            fact["options"] = new JsonArray([.. options[(int)row["_id"]!].Select(value => (JsonNode)value)]);
        });

        Dictionary<string, IDictionary<string, object?>> defaults = (await db.QueryAsync("""
            SELECT p.Name AS Project, s.Name AS Status, o.UserName AS Owner, pr.Name AS Priority, am.Name AS AffectedMilestone, a.UserName AS AssignedTo,
                CASE d.IsPrivate WHEN 1 THEN 'True' END AS Private, c.Name AS Category, CONVERT(varchar(10), d.DueInDays) AS DueDate, t.Name AS Type,
                CONVERT(varchar(10), NULLIF(d.Progress, 0)) AS Progress, m.Name AS Milestone, CONVERT(varchar(10), NULLIF(d.Estimation, 0)) AS Estimation,
                r.Name AS Resolution
            FROM ProjectDefaults d JOIN Projects p ON p.Id = d.ProjectId LEFT JOIN Statuses s ON s.Id = d.StatusId LEFT JOIN Users o ON o.Id = d.OwnerId
            LEFT JOIN Priorities pr ON pr.Id = d.PriorityId LEFT JOIN Milestones am ON am.Id = d.AffectedMilestoneId LEFT JOIN Users a ON a.Id = d.AssignedToId
            LEFT JOIN Categories c ON c.Id = d.CategoryId LEFT JOIN IssueTypes t ON t.Id = d.TypeId LEFT JOIN Milestones m ON m.Id = d.MilestoneId
            LEFT JOIN Resolutions r ON r.Id = d.ResolutionId
            """)).Cast<IDictionary<string, object?>>().ToDictionary(row => (string)row["Project"]!);
        await AddAsync("project default", """
            SELECT p.Name AS project, f.Field AS _field, f.ShownOnNew AS [shown on new], f.ShownOnExisting AS [shown on existing]
            FROM ProjectFields f JOIN Projects p ON p.Id = f.ProjectId
            """, (fact, row) =>
        {
            string field = (string)row["_field"]!;
            fact["field"] = FieldNames[field];
            fact["value"] = (string?)defaults[(string)row["project"]!][field];
        });
        await AddAsync("project notification", """
            SELECT p.Name AS project, u.UserName AS [user] FROM ProjectSubscriptions s JOIN Projects p ON p.Id = s.ProjectId JOIN Users u ON u.Id = s.UserId
            """);

        ILookup<int, JsonObject> clauses = (await db.QueryAsync("""
            SELECT c.QueryId, c.JoinOperator, c.Comparison, CASE c.Field WHEN 'IssueTypeId' THEN 'Type' WHEN 'IssueStatusId' THEN 'Status'
                WHEN 'IssuePriorityId' THEN 'Priority' WHEN 'IssueAssignedUserId' THEN 'Assigned' ELSE f.Name END AS Field,
                COALESCE(t.Name, s.Name, p.Name, u.UserName, c.Value) AS Value
            FROM QueryClauses c LEFT JOIN CustomFields f ON f.Id = c.CustomFieldId
            LEFT JOIN IssueTypes t ON c.Field = 'IssueTypeId' AND CONVERT(nvarchar(50), t.Id) = c.Value
            LEFT JOIN Statuses s ON c.Field = 'IssueStatusId' AND CONVERT(nvarchar(50), s.Id) = c.Value
            LEFT JOIN Priorities p ON c.Field = 'IssuePriorityId' AND CONVERT(nvarchar(50), p.Id) = c.Value
            LEFT JOIN Users u ON c.Field = 'IssueAssignedUserId' AND CONVERT(nvarchar(50), u.Id) = c.Value
            ORDER BY c.Id
            """)).ToLookup(row => (int)row.QueryId, row => new JsonObject
        {
            ["join"] = (string)row.JoinOperator,
            ["field"] = (string)row.Field,
            ["compare"] = Comparisons[(string)row.Comparison],
            ["value"] = (string)row.Value,
        });
        await AddAsync("query", """
            SELECT p.Name AS project, u.UserName AS owner, q.Name AS name, q.IsPublic AS [public], q.Id AS _id
            FROM Queries q JOIN Projects p ON p.Id = q.ProjectId JOIN Users u ON u.Id = q.UserId
            """, (fact, row) => fact["clauses"] = new JsonArray([.. clauses[(int)row["_id"]!]]));

        ILookup<int, string> votes = (await db.QueryAsync<(int, string)>("SELECT v.IssueId, u.UserName FROM IssueVotes v JOIN Users u ON u.Id = v.UserId"))
            .ToLookup(row => row.Item1, row => row.Item2);
        ILookup<int, (string Name, int Type, string Value)> values = (await db.QueryAsync<(int, string, int, string)>(
            "SELECT v.IssueId, f.Name, f.FieldType, v.Value FROM CustomFieldValues v JOIN CustomFields f ON f.Id = v.CustomFieldId WHERE v.Value <> ''"))
            .ToLookup(row => row.Item1, row => (row.Item2, row.Item3, row.Item4));
        await AddAsync("issue", """
            SELECT p.Name AS project, i.Title AS title, i.Description AS description, s.Name AS status, ISNULL(s.IsClosed, 0) AS closed, pr.Name AS priority,
                t.Name AS type, c.Name AS category, m.Name AS milestone, am.Name AS [affected milestone], r.Name AS resolution, cu.UserName AS creator,
                o.UserName AS owner, a.UserName AS assigned, i.DueDate AS due, i.IsPrivate AS private, i.Estimation AS estimation, i.Progress AS progress,
                i.IsDeleted AS deleted, i.Id AS _id
            FROM Issues i JOIN Projects p ON p.Id = i.ProjectId JOIN Users cu ON cu.Id = i.CreatedById LEFT JOIN Statuses s ON s.Id = i.StatusId
            LEFT JOIN Priorities pr ON pr.Id = i.PriorityId LEFT JOIN IssueTypes t ON t.Id = i.TypeId LEFT JOIN Categories c ON c.Id = i.CategoryId
            LEFT JOIN Milestones m ON m.Id = i.MilestoneId LEFT JOIN Milestones am ON am.Id = i.AffectedMilestoneId
            LEFT JOIN Resolutions r ON r.Id = i.ResolutionId LEFT JOIN Users o ON o.Id = i.OwnerId LEFT JOIN Users a ON a.Id = i.AssignedToId
            """, (fact, row) =>
        {
            int id = (int)row["_id"]!;
            fact["votes"] = List(votes[id]);
            JsonObject fields = [];
            foreach ((string name, int type, string value) in values[id])
                fields[name] = type switch
                {
                    3 => Day(DateTime.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture)),
                    5 => bool.Parse(value),
                    _ => value,
                };
            fact["custom fields"] = fields;
        });

        const string Of = "JOIN Issues i ON i.Id = x.IssueId JOIN Users u ON u.Id = x.UserId";
        await AddAsync("comment", $"SELECT i.Title AS issue, u.UserName AS author, x.Text AS text FROM Comments x {Of}");
        await AddAsync("time entry", $"""
            SELECT i.Title AS issue, u.UserName AS [user], x.WorkDate AS date, x.Hours AS hours, ISNULL(c.Text, '') AS comment
            FROM TimeEntries x {Of} LEFT JOIN Comments c ON c.Id = x.CommentId
            """);
        await AddAsync("attachment", $"""
            SELECT i.Title AS issue, x.Name AS name, x.Description AS description, x.Size AS size, x.ContentType AS [content type], u.UserName AS creator,
                x.Content AS _content FROM Attachments x {Of}
            """, (fact, row) => fact["content hash"] = Convert.ToHexStringLower(SHA256.HashData((byte[])row["_content"]!)));
        await AddAsync("history", $"SELECT i.Title AS issue, u.UserName AS [user], x.Field AS item, x.OldValue AS old, x.NewValue AS new FROM IssueHistory x {Of}");
        await AddAsync("subscription", $"SELECT i.Title AS issue, u.UserName AS [user] FROM IssueSubscriptions x {Of}");
        await AddAsync("revision", """
            SELECT i.Title AS issue, x.Revision AS revision, x.Repository AS repository, x.Author AS author, CONVERT(datetime, x.RevisionDate, 126) AS date,
                x.Message AS message, x.Changeset AS changeset, x.Branch AS branch FROM IssueRevisions x JOIN Issues i ON i.Id = x.IssueId
            """);
        await AddAsync("issue link", """
            SELECT CASE x.Kind WHEN 0 THEN 'parent' ELSE 'related' END AS kind, a.Title AS [from], b.Title AS [to]
            FROM IssueLinks x JOIN Issues a ON a.Id = x.FromIssueId JOIN Issues b ON b.Id = x.ToIssueId
            """);
        return facts;
    }

    // one text for one fact, whatever the order of its fields
    public static string Canonical(JsonNode? node) => node switch
    {
        null => "null",
        JsonArray list => $"[{string.Join(",", list.Select(Canonical))}]",
        JsonObject fields => $"{{{string.Join(",", fields.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key}:{Canonical(pair.Value)}"))}}}",
        JsonValue value when value.GetValueKind() == System.Text.Json.JsonValueKind.Number => double.Parse(value.ToJsonString(), CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
        JsonValue value when value.GetValueKind() == System.Text.Json.JsonValueKind.String => $"\"{value.GetValue<string>()}\"",
        _ => node.ToJsonString(),
    };
}
