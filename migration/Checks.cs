using Dapper;
using Microsoft.Data.SqlClient;
using WebFormsUpgrade.Domain;

namespace WebFormsUpgrade.Migration;

public record Problem(string What, IReadOnlyList<string> Rows);

// what needs a person before anything is copied
public static class Checks
{
    public static readonly string[] OldTables =
    [
        "Applications", "Users", "Memberships", "Profiles", "Roles", "UsersInRoles", "UsersOpenAuthAccounts", "UsersOpenAuthData",
        "BugNet_ApplicationLog", "BugNet_DefaultValues", "BugNet_DefaultValuesVisibility", "BugNet_HostSettings", "BugNet_IssueAttachments",
        "BugNet_IssueComments", "BugNet_IssueHistory", "BugNet_IssueNotifications", "BugNet_IssueRevisions", "BugNet_Issues", "BugNet_IssueVotes",
        "BugNet_IssueWorkReports", "BugNet_Languages", "BugNet_Permissions", "BugNet_ProjectCategories", "BugNet_ProjectCustomFields",
        "BugNet_ProjectCustomFieldSelections", "BugNet_ProjectCustomFieldTypes", "BugNet_ProjectCustomFieldValues", "BugNet_ProjectIssueTypes",
        "BugNet_ProjectMailBoxes", "BugNet_ProjectMilestones", "BugNet_ProjectNotifications", "BugNet_ProjectPriorities", "BugNet_ProjectResolutions",
        "BugNet_Projects", "BugNet_ProjectStatus", "BugNet_Queries", "BugNet_QueryClauses", "BugNet_RelatedIssues", "BugNet_RequiredFieldList",
        "BugNet_RolePermissions", "BugNet_Roles", "BugNet_UserProfiles", "BugNet_UserProjects", "BugNet_UserRoles",
    ];

    // child table, child column, parent table, parent key
    private static readonly (string Table, string Column, string Parent, string Key)[] References =
    [
        .. Many("BugNet_Projects", "ProjectId", "BugNet_DefaultValues", "BugNet_DefaultValuesVisibility", "BugNet_Issues", "BugNet_ProjectCategories",
            "BugNet_ProjectCustomFields", "BugNet_ProjectIssueTypes", "BugNet_ProjectMilestones", "BugNet_ProjectNotifications",
            "BugNet_ProjectPriorities", "BugNet_ProjectResolutions", "BugNet_ProjectStatus", "BugNet_Queries", "BugNet_Roles", "BugNet_UserProjects"),
        .. Many("BugNet_Issues", "IssueId", "BugNet_IssueAttachments", "BugNet_IssueComments", "BugNet_IssueHistory", "BugNet_IssueNotifications",
            "BugNet_IssueRevisions", "BugNet_IssueVotes", "BugNet_IssueWorkReports", "BugNet_ProjectCustomFieldValues"),
        .. Many("Users", "UserId", "BugNet_IssueAttachments", "BugNet_IssueComments", "BugNet_IssueHistory", "BugNet_IssueNotifications",
            "BugNet_IssueVotes", "BugNet_IssueWorkReports", "BugNet_ProjectNotifications", "BugNet_Queries", "BugNet_UserProjects", "BugNet_UserRoles"),
        ("BugNet_Projects", "ProjectManagerUserId", "Users", "UserId"),
        ("BugNet_Projects", "ProjectCreatorUserId", "Users", "UserId"),
        ("BugNet_Issues", "IssueCreatorUserId", "Users", "UserId"),
        ("BugNet_Issues", "IssueAssignedUserId", "Users", "UserId"),
        ("BugNet_Issues", "IssueOwnerUserId", "Users", "UserId"),
        ("BugNet_Issues", "LastUpdateUserId", "Users", "UserId"),
        ("BugNet_Issues", "IssueTypeId", "BugNet_ProjectIssueTypes", "IssueTypeId"),
        ("BugNet_Issues", "IssueStatusId", "BugNet_ProjectStatus", "StatusId"),
        ("BugNet_Issues", "IssuePriorityId", "BugNet_ProjectPriorities", "PriorityId"),
        ("BugNet_Issues", "IssueCategoryId", "BugNet_ProjectCategories", "CategoryId"),
        ("BugNet_Issues", "IssueMilestoneId", "BugNet_ProjectMilestones", "MilestoneId"),
        ("BugNet_Issues", "IssueAffectedMilestoneId", "BugNet_ProjectMilestones", "MilestoneId"),
        ("BugNet_Issues", "IssueResolutionId", "BugNet_ProjectResolutions", "ResolutionId"),
        ("BugNet_RelatedIssues", "PrimaryIssueId", "BugNet_Issues", "IssueId"),
        ("BugNet_RelatedIssues", "SecondaryIssueId", "BugNet_Issues", "IssueId"),
        ("BugNet_RolePermissions", "RoleId", "BugNet_Roles", "RoleId"),
        ("BugNet_UserRoles", "RoleId", "BugNet_Roles", "RoleId"),
        ("BugNet_ProjectCustomFieldSelections", "CustomFieldId", "BugNet_ProjectCustomFields", "CustomFieldId"),
        ("BugNet_ProjectCustomFieldValues", "CustomFieldId", "BugNet_ProjectCustomFields", "CustomFieldId"),
        ("BugNet_QueryClauses", "QueryId", "BugNet_Queries", "QueryId"),
    ];

    // a value that the new app does not know
    private static readonly (string Table, string Column, string Allowed)[] Values =
    [
        ("BugNet_Projects", "ProjectAccessType", Numbers<ProjectAccess>()),
        ("BugNet_Projects", "AttachmentStorageType", Numbers<AttachmentStorage>()),
        ("BugNet_RolePermissions", "PermissionId", Numbers<Permission>()),
        ("BugNet_ProjectCustomFields", "CustomFieldTypeId", Numbers<CustomFieldType>()),
        ("BugNet_ProjectCustomFields", "CustomFieldDataType", Numbers<CustomFieldDataType>()),
        ("BugNet_RelatedIssues", "RelationType", Numbers<IssueLinkKind>()),
        ("BugNet_Issues", "IssueVisibility", "0, 1"),
        ("BugNet_DefaultValues", "IssueVisibility", "0, 1"),
        ("Memberships", "PasswordFormat", "0, 1, 2"),
    ];

    private static readonly (string What, string Sql)[] Others =
    [
        ("Two different values for one custom field of one issue. Keep one row in BugNet_ProjectCustomFieldValues.", """
            SELECT CONCAT('issue ', IssueId, ', custom field ', CustomFieldId, ', ', COUNT(*), ' rows') FROM dbo.BugNet_ProjectCustomFieldValues
            GROUP BY IssueId, CustomFieldId HAVING COUNT(DISTINCT CONVERT(varbinary(max), CustomFieldValue)) > 1
            """),
        ("Two users with the same user name. Rename or remove one of them.",
            "SELECT CONCAT(UserName, ', ', COUNT(*), ' users') FROM dbo.Users GROUP BY UserName HAVING COUNT(*) > 1"),
        ("A saved query uses a field that the new app does not know. Delete the condition or the query.", $"""
            SELECT CONCAT('query ', QueryId, ', field ', FieldName) FROM dbo.BugNet_QueryClauses
            WHERE ISNULL(CustomFieldId, 0) = 0 AND FieldName NOT IN ('', {string.Join(", ", QueryFields.All.Select(name => $"'{name}'"))})
            """),
    ];

    public static async Task<IReadOnlyList<Problem>> RunAsync(SqlConnection old)
    {
        HashSet<string> found = [.. await old.QueryAsync<string>("SELECT name FROM sys.tables WHERE schema_id = SCHEMA_ID('dbo')")];
        string[] missing = [.. OldTables.Where(name => !found.Contains(name))];
        if (missing.Length > 0)
            return [new("Tables are missing. This must be a BugNET database that its own installer has updated to the last version.", missing)];

        List<Problem> problems = [];
        foreach ((string table, string column, string parent, string key) in References)
        {
            await AddAsync($"{table}.{column} points at a row that is not in {parent}.", $"""
                SELECT CONCAT(t.{column}, ' in ', COUNT(*), ' rows') FROM dbo.{table} t
                WHERE t.{column} IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.{parent} x WHERE x.{key} = t.{column}) GROUP BY t.{column}
                """);
        }
        foreach ((string table, string column, string allowed) in Values)
        {
            await AddAsync($"{table}.{column} holds a value that the new app does not know.",
                $"SELECT CONCAT({column}, ' in ', COUNT(*), ' rows') FROM dbo.{table} WHERE {column} NOT IN ({allowed}) GROUP BY {column}");
        }
        foreach ((string what, string sql) in Others) await AddAsync(what, sql);
        return problems;

        async Task AddAsync(string what, string sql)
        {
            string[] rows = [.. await old.QueryAsync<string>(sql, commandTimeout: 0)];
            if (rows.Length > 0) problems.Add(new(what, rows));
        }
    }

    private static IEnumerable<(string, string, string, string)> Many(string parent, string key, params string[] tables) =>
        tables.Select(table => (table, key, parent, key));

    private static string Numbers<T>() where T : struct, Enum => string.Join(", ", Enum.GetValues<T>().Select(value => Convert.ToInt32(value)));
}
