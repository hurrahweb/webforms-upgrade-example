using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using WebFormsUpgrade.Domain;

namespace WebFormsUpgrade.Migration;

// how each old table becomes a new one
public partial class Maps(OldClock clock, SecretText secrets)
{
    public static readonly DateTime LockedUntilUnlocked = new(9999, 12, 31);

    private static readonly PasswordHasher<object> Hasher = new();

    public static readonly string[] DroppedSettings =
    [
        "Pop3%", "Repository%", "EnableRepositoryCreation", "Svn%", "OpenIdAuthentication", "Google%", "Facebook%", "Twitter%", "Microsoft%",
        "ApplicationDefaultLanguage", "Version",
    ];

    [GeneratedRegex(@"^(?<name>.+)\.[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}(?<end>\.[^.]*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex DiskNameWithId { get; }

    public static string ShownName(string diskName) => DiskNameWithId.Replace(diskName, "${name}${end}");

    public static string Issue(string column = "t.IssueId") => $"CONCAT('issue ', {column})";

    private static string UserName(string column = "t.UserId") => $"(SELECT u.UserName FROM dbo.Users u WHERE u.UserId = {column})";

    private static Column Same(string name, string? old = null) => new(name, row => row[old ?? name]);

    private Column Utc(string name, string old = "DateCreated") => new(name, row => row[old] is DateTime time ? clock.ToUtc(time) : null);

    private static Column Day(string name, string old) => new(name, row => (row[old] as DateTime?)?.Date);

    // the old membership provider stores UTC, and 1754-01-01 for "never"
    private static Column MembershipTime(string name, string old) => new(name, row => row[old] is DateTime time && time.Year > 1754 ? time : null);

    private static Map Lookup(string oldTable, string newTable, string id, string name, string image, params Column[] more) =>
        new(oldTable, newTable, $"t.{id}", "Id", "t.*", [Same("Id", id), Same("ProjectId"), Same("Name", name), Same("ImageName", image), Same("SortOrder"), .. more])
        { HasIdentity = true };

    private static Drop Repeated(string table, string id, string group, string order, string reason, string describe) =>
        new($"EXISTS (SELECT 1 FROM dbo.{table} x WHERE x.{group} = t.{group} AND x.UserId = t.UserId AND ({order}))", reason, describe);

    // parents come before the rows that point at them
    public IReadOnlyList<Map> All() =>
    [
        new("Users", "Users", "t.UserId", "Id",
            """
            t.UserId, t.UserName, t.LastActivityDate, p.FirstName, p.LastName, p.DisplayName, p.IssuesPageSize, p.ReceiveEmailNotifications,
            p.SelectedIssueColumns, m.Email, m.Password, m.PasswordFormat, m.PasswordSalt, m.IsApproved, m.IsLockedOut, m.CreateDate,
            m.LastLoginDate, m.LastPasswordChangedDate
            """,
            [
                Same("Id", "UserId"), Same("UserName"), Same("FirstName"), Same("LastName"), new("DisplayName", row => row["DisplayName"] ?? row["UserName"]),
                Same("Email"),
                new("PasswordHash", NewPasswordHash, (row, hash) => row["PasswordFormat"] is 0
                    ? hash is string text && Hasher.VerifyHashedPassword(Hasher, text, row.Text("Password")!) == PasswordVerificationResult.Success
                    : Equals(hash, NewPasswordHash(row))),
                new("OldPasswordSalt", row => row["PasswordFormat"] is 1 ? row["PasswordSalt"] : null),
                new("IsApproved", row => row["IsApproved"] ?? false),
                new("LockedUntil", row => row["IsLockedOut"] is true ? LockedUntilUnlocked : null),
                new("WantsEmail", row => row["ReceiveEmailNotifications"] ?? true),
                new("IssuePageSize", row => row["IssuesPageSize"] ?? 10), Same("IssueColumns", "SelectedIssueColumns"),
                new("CreatedAt", row => row["CreateDate"] ?? row["LastActivityDate"]), MembershipTime("LastSignInAt", "LastLoginDate"),
                MembershipTime("LastActivityAt", "LastActivityDate"), MembershipTime("PasswordChangedAt", "LastPasswordChangedDate"),
            ])
        {
            From = "dbo.Users t LEFT JOIN dbo.Memberships m ON m.UserId = t.UserId LEFT JOIN dbo.BugNet_UserProfiles p ON p.UserName = t.UserName",
        },

        new("BugNet_Projects", "Projects", "t.ProjectId", "Id", "t.*",
            [
                Same("Id", "ProjectId"), Same("Name", "ProjectName"), Same("Code", "ProjectCode"), Same("Description", "ProjectDescription"),
                Same("AccessType", "ProjectAccessType"), Same("IsDisabled", "ProjectDisabled"), Same("ManagerId", "ProjectManagerUserId"),
                Same("CreatedById", "ProjectCreatorUserId"), Utc("CreatedAt"), Same("AllowsAttachments", "AllowAttachments"),
                new("AttachmentStorage", row => row["AttachmentStorageType"] ?? 0), Same("UploadFolder", "AttachmentUploadPath"),
                Same("AllowsVoting", "AllowIssueVoting"), Same("ImageContent", "ProjectImageFileContent"), Same("ImageName", "ProjectImageFileName"),
                Same("ImageContentType", "ProjectImageContentType"),
            ]) { HasIdentity = true },

        new("BugNet_UserProjects", "ProjectMembers", "t.ProjectId, t.UserId", "ProjectId, UserId", "t.*",
            [Same("ProjectId"), Same("UserId"), Same("IssueColumns", "SelectedIssueColumns"), Utc("CreatedAt")]),

        new("BugNet_ProjectNotifications", "ProjectSubscriptions", "t.ProjectId, t.UserId", "ProjectId, UserId", "t.*", [Same("ProjectId"), Same("UserId")])
        {
            Drops = [Repeated("BugNet_ProjectNotifications", "ProjectNotificationId", "ProjectId", "x.ProjectNotificationId < t.ProjectNotificationId",
                "the same person is subscribed twice, so the oldest row stays", $"CONCAT('project ', t.ProjectId, ', ', {UserName()})")],
        },

        new("BugNet_Roles", "Roles", "t.RoleId", "Id", "t.*",
            [Same("Id", "RoleId"), Same("ProjectId"), Same("Name", "RoleName"), Same("Description", "RoleDescription"), Same("IsAutoAssigned", "AutoAssign")])
        { HasIdentity = true },
        new("BugNet_RolePermissions", "RolePermissions", "t.RoleId, t.PermissionId", "RoleId, PermissionId", "t.*", [Same("RoleId"), Same("PermissionId")]),
        new("BugNet_UserRoles", "UserRoles", "t.UserId, t.RoleId", "UserId, RoleId", "t.*", [Same("UserId"), Same("RoleId")]),

        new("BugNet_ProjectCategories", "Categories", "t.CategoryId", "Id", "t.CategoryId, t.ProjectId, t.CategoryName, t.Disabled",
            [Same("Id", "CategoryId"), Same("ProjectId"), Same("ParentId", "ParentCategoryId"), Same("Name", "CategoryName"), Same("IsDisabled", "Disabled")])
        {
            HasIdentity = true,
            Links = [new("ParentCategoryId", "BugNet_ProjectCategories", "CategoryId", "CONCAT('category ', t.CategoryId, ' ', t.CategoryName)")],
        },
        Lookup("BugNet_ProjectStatus", "Statuses", "StatusId", "StatusName", "StatusImageUrl", Same("IsClosed", "IsClosedState")),
        Lookup("BugNet_ProjectPriorities", "Priorities", "PriorityId", "PriorityName", "PriorityImageUrl"),
        Lookup("BugNet_ProjectIssueTypes", "IssueTypes", "IssueTypeId", "IssueTypeName", "IssueTypeImageUrl"),
        Lookup("BugNet_ProjectResolutions", "Resolutions", "ResolutionId", "ResolutionName", "ResolutionImageUrl"),
        Lookup("BugNet_ProjectMilestones", "Milestones", "MilestoneId", "MilestoneName", "MilestoneImageUrl", Day("DueDate", "MilestoneDueDate"),
            Day("ReleaseDate", "MilestoneReleaseDate"), Same("Notes", "MilestoneNotes"), Same("IsCompleted", "MilestoneCompleted"), Utc("CreatedAt")),

        new("BugNet_ProjectCustomFields", "CustomFields", "t.CustomFieldId", "Id", "t.*",
            [
                Same("Id", "CustomFieldId"), Same("ProjectId"), Same("Name", "CustomFieldName"), Same("FieldType", "CustomFieldTypeId"),
                Same("DataType", "CustomFieldDataType"), Same("IsRequired", "CustomFieldRequired"),
            ]) { HasIdentity = true },
        new("BugNet_ProjectCustomFieldSelections", "CustomFieldOptions", "t.CustomFieldSelectionId", "Id", "t.*",
            [
                Same("Id", "CustomFieldSelectionId"), Same("CustomFieldId"), Same("Name", "CustomFieldSelectionName"),
                Same("Value", "CustomFieldSelectionValue"), Same("SortOrder", "CustomFieldSelectionSortOrder"),
            ]) { HasIdentity = true },

        new("BugNet_DefaultValues", "ProjectDefaults", "t.ProjectId", "ProjectId",
            "t.ProjectId, t.IssueVisibility, t.IssueDueDate, t.IssueProgress, t.IssueEstimation, t.OwnedByNotify, t.AssignedToNotify",
            [
                Same("ProjectId"), Same("TypeId", "DefaultType"), Same("StatusId"), Same("PriorityId", "IssuePriorityId"),
                Same("CategoryId", "IssueCategoryId"), Same("MilestoneId", "IssueMilestoneId"), Same("AffectedMilestoneId", "IssueAffectedMilestoneId"),
                Same("ResolutionId", "IssueResolutionId"), Same("OwnerId", "IssueOwnerUserId"), Same("AssignedToId", "IssueAssignedUserId"),
                new("IsPrivate", row => row["IssueVisibility"] is int value ? value == 1 : null), Same("DueInDays", "IssueDueDate"),
                Same("Progress", "IssueProgress"), Same("Estimation", "IssueEstimation"), new("NotifiesOwner", row => row["OwnedByNotify"] ?? true),
                new("NotifiesAssignedTo", row => row["AssignedToNotify"] ?? true),
            ])
        {
            Links =
            [
                Default("DefaultType", "BugNet_ProjectIssueTypes", "IssueTypeId"), Default("StatusId", "BugNet_ProjectStatus", "StatusId"),
                Default("IssuePriorityId", "BugNet_ProjectPriorities", "PriorityId"), Default("IssueCategoryId", "BugNet_ProjectCategories", "CategoryId"),
                Default("IssueMilestoneId", "BugNet_ProjectMilestones", "MilestoneId"),
                Default("IssueAffectedMilestoneId", "BugNet_ProjectMilestones", "MilestoneId"),
                Default("IssueResolutionId", "BugNet_ProjectResolutions", "ResolutionId"),
                Default("IssueOwnerUserId", "Users", "UserId"), Default("IssueAssignedUserId", "Users", "UserId"),
            ],
        },
        new("BugNet_DefaultValuesVisibility", "ProjectFields", "t.ProjectId, f.Field COLLATE Latin1_General_BIN2", "ProjectId, Field COLLATE Latin1_General_BIN2",
            "t.ProjectId, f.Field, f.ShownOnNew, f.ShownOnExisting", [Same("ProjectId"), Same("Field"), Same("ShownOnNew"), Same("ShownOnExisting")])
        {
            RowsPerOldRow = 13,
            From = """
                dbo.BugNet_DefaultValuesVisibility t CROSS APPLY (VALUES
                    ('Status', t.StatusVisibility, t.StatusEditVisibility), ('Owner', t.OwnedByVisibility, t.OwnedByEditVisibility),
                    ('Priority', t.PriorityVisibility, t.PriorityEditVisibility), ('AssignedTo', t.AssignedToVisibility, t.AssignedToEditVisibility),
                    ('Private', t.PrivateVisibility, t.PrivateEditVisibility), ('Category', t.CategoryVisibility, t.CategoryEditVisibility),
                    ('DueDate', t.DueDateVisibility, t.DueDateEditVisibility), ('Type', t.TypeVisibility, t.TypeEditVisibility),
                    ('Progress', t.PercentCompleteVisibility, t.PercentCompleteEditVisibility), ('Milestone', t.MilestoneVisibility, t.MilestoneEditVisibility),
                    ('Estimation', t.EstimationVisibility, t.EstimationEditVisibility), ('Resolution', t.ResolutionVisibility, t.ResolutionEditVisibility),
                    ('AffectedMilestone', t.AffectedMilestoneVisibility, t.AffectedMilestoneEditVisibility)) f (Field, ShownOnNew, ShownOnExisting)
                """,
        },

        new("BugNet_Issues", "Issues", "t.IssueId", "Id", "t.*",
            [
                Same("Id", "IssueId"), Same("ProjectId"), Same("Title", "IssueTitle"), Same("Description", "IssueDescription"), Same("TypeId", "IssueTypeId"),
                Same("StatusId", "IssueStatusId"), Same("PriorityId", "IssuePriorityId"), Same("CategoryId", "IssueCategoryId"),
                Same("MilestoneId", "IssueMilestoneId"), Same("AffectedMilestoneId", "IssueAffectedMilestoneId"), Same("ResolutionId", "IssueResolutionId"),
                Same("CreatedById", "IssueCreatorUserId"), Same("AssignedToId", "IssueAssignedUserId"), Same("OwnerId", "IssueOwnerUserId"),
                Same("UpdatedById", "LastUpdateUserId"), Day("DueDate", "IssueDueDate"), new("IsPrivate", row => row["IssueVisibility"] is 1),
                Same("Estimation", "IssueEstimation"), Same("Progress", "IssueProgress"), Same("IsDeleted", "Disabled"), Utc("CreatedAt"),
                Utc("UpdatedAt", "LastUpdate"),
            ]) { HasIdentity = true },
        new("BugNet_IssueComments", "Comments", "t.IssueCommentId", "Id", "t.*",
            [Same("Id", "IssueCommentId"), Same("IssueId"), Same("UserId"), Same("Text", "Comment"), Utc("CreatedAt")]) { HasIdentity = true },
        new("BugNet_IssueAttachments", "Attachments", "t.IssueAttachmentId", "Id", "t.*",
            [
                Same("Id", "IssueAttachmentId"), Same("IssueId"), Same("UserId"),
                new("Name", row => row["Attachment"] is null ? ShownName(row.Text("FileName")!) : row["FileName"]),
                new("DiskName", row => row["Attachment"] is null ? row["FileName"] : null), Same("Content", "Attachment"), Same("Description"),
                Same("Size", "FileSize"), Same("ContentType"), Utc("CreatedAt"),
            ]) { HasIdentity = true },
        new("BugNet_IssueHistory", "IssueHistory", "t.IssueHistoryId", "Id", "t.*",
            [
                Same("Id", "IssueHistoryId"), Same("IssueId"), Same("UserId"), Same("Field", "FieldChanged"), Same("OldValue"), Same("NewValue"),
                Utc("CreatedAt"),
            ]) { HasIdentity = true },
        new("BugNet_IssueVotes", "IssueVotes", "t.IssueId, t.UserId", "IssueId, UserId", "t.*", [Same("IssueId"), Same("UserId"), Utc("CreatedAt")])
        {
            Drops = [Repeated("BugNet_IssueVotes", "IssueVoteId", "IssueId",
                "x.DateCreated < t.DateCreated OR x.DateCreated = t.DateCreated AND x.IssueVoteId < t.IssueVoteId",
                "the same person voted twice, so the oldest vote stays", $"CONCAT({Issue()}, ', ', {UserName()})")],
        },
        new("BugNet_IssueNotifications", "IssueSubscriptions", "t.IssueId, t.UserId", "IssueId, UserId", "t.*", [Same("IssueId"), Same("UserId")])
        {
            Drops = [Repeated("BugNet_IssueNotifications", "IssueNotificationId", "IssueId", "x.IssueNotificationId < t.IssueNotificationId",
                "the same person is subscribed twice, so the oldest row stays", $"CONCAT({Issue()}, ', ', {UserName()})")],
        },
        new("BugNet_IssueRevisions", "IssueRevisions", "t.IssueRevisionId", "Id", "t.*",
            [
                Same("Id", "IssueRevisionId"), Same("IssueId"), Same("Revision"), Same("Repository"), Same("Author", "RevisionAuthor"), Same("RevisionDate"),
                Same("Message", "RevisionMessage"), Same("Branch"), Same("Changeset"), Utc("CreatedAt"),
            ]) { HasIdentity = true },
        new("BugNet_IssueWorkReports", "TimeEntries", "t.IssueWorkReportId", "Id", "t.IssueWorkReportId, t.IssueId, t.UserId, t.WorkDate, t.Duration",
            [
                Same("Id", "IssueWorkReportId"), Same("IssueId"), Same("UserId"), Day("WorkDate", "WorkDate"), Same("Hours", "Duration"),
                Same("CommentId", "IssueCommentId"),
            ])
        {
            HasIdentity = true,
            Links = [new("IssueCommentId", "BugNet_IssueComments", "IssueCommentId", $"CONCAT('time entry ', t.IssueWorkReportId, ', ', {Issue()})")],
        },
        new("BugNet_RelatedIssues", "IssueLinks", "t.PrimaryIssueId, t.SecondaryIssueId, t.RelationType", "FromIssueId, ToIssueId, Kind", "t.*",
            [Same("FromIssueId", "PrimaryIssueId"), Same("ToIssueId", "SecondaryIssueId"), Same("Kind", "RelationType")]),
        new("BugNet_ProjectCustomFieldValues", "CustomFieldValues", "t.IssueId, t.CustomFieldId", "IssueId, CustomFieldId", "t.*",
            [Same("IssueId"), Same("CustomFieldId"), Same("Value", "CustomFieldValue")])
        {
            Drops = [new("""
                EXISTS (SELECT 1 FROM dbo.BugNet_ProjectCustomFieldValues x
                    WHERE x.IssueId = t.IssueId AND x.CustomFieldId = t.CustomFieldId AND x.CustomFieldValueId < t.CustomFieldValueId)
                """, "the same value is stored twice, so the oldest row stays", $"CONCAT({Issue()}, ', custom field ', t.CustomFieldId)")],
        },

        new("BugNet_Queries", "Queries", "t.QueryId", "Id", "t.*",
            [Same("Id", "QueryId"), Same("ProjectId"), Same("UserId"), Same("Name", "QueryName"), Same("IsPublic")]) { HasIdentity = true },
        new("BugNet_QueryClauses", "QueryClauses", "t.QueryClauseId", "Id", "t.*, NULLIF(t.CustomFieldId, 0) AS FieldId",
            [
                Same("Id", "QueryClauseId"), Same("QueryId"), Same("JoinOperator", "BooleanOperator"), Same("Field", "FieldName"),
                Same("Comparison", "ComparisonOperator"), Same("Value", "FieldValue"), Same("DataType"), Same("CustomFieldId", "FieldId"),
            ])
        {
            HasIdentity = true,
            Drops = [new("t.CustomFieldId > 0 AND NOT EXISTS (SELECT 1 FROM dbo.BugNet_ProjectCustomFields x WHERE x.CustomFieldId = t.CustomFieldId)",
                "the custom field of this condition is deleted, so the saved query finds more issues than before",
                "CONCAT('query ', t.QueryId, ' ', (SELECT q.QueryName FROM dbo.BugNet_Queries q WHERE q.QueryId = t.QueryId), ', field ', t.FieldName)")],
        },

        new("BugNet_HostSettings", "Settings", "t.SettingName COLLATE Latin1_General_BIN2", "Name COLLATE Latin1_General_BIN2", "t.*",
            [
                Same("Name", "SettingName"),
                new("Value", row => IsSecret(row) ? secrets.Encrypt(row.Text("SettingValue")!) : row["SettingValue"],
                    (row, value) => IsSecret(row)
                        ? value is string text && text != row.Text("SettingValue") && secrets.Decrypt(text) == row.Text("SettingValue")
                        : Equals(value, row["SettingValue"])),
            ])
        {
            Drops = [new(string.Join(" OR ", DroppedSettings.Select(name => $"t.SettingName LIKE '{name}'")), "the new app does not use this setting", """
                CONCAT(t.SettingName, ' = ', CASE WHEN ISNULL(t.SettingValue, '') = '' THEN '(empty)'
                    WHEN t.SettingName LIKE '%Password%' OR t.SettingName LIKE '%Secret%' OR t.SettingName LIKE '%Key' THEN '(hidden)' ELSE t.SettingValue END)
                """)],
        },

        new("BugNet_ApplicationLog", "Log", "t.Id", "Id", "t.*",
            [
                Same("Id"), Utc("CreatedAt", "Date"), Same("Level"), Same("Logger"), Same("Thread"), Same("UserName", "User"), Same("Message"),
                Same("Exception"),
            ]) { HasIdentity = true },
    ];

    private static Link Default(string column, string table, string key) => new(column, table, key, "CONCAT('defaults of project ', t.ProjectId)");

    private static bool IsSecret(OldRow row) => SettingDefaults.Secret.Contains(row.Text("SettingName")!) && !string.IsNullOrEmpty(row.Text("SettingValue"));

    // 0 is readable text, 1 is a hash, and 2 can only be read with the old site's machine key
    private static string? NewPasswordHash(OldRow row) => row["PasswordFormat"] switch
    {
        0 => Hasher.HashPassword(Hasher, row.Text("Password")!),
        1 => row.Text("Password"),
        _ => null,
    };
}
