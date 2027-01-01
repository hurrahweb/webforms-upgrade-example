namespace WebFormsUpgrade.Domain;

// every number and name here is stored, and a check rule in the database repeats it

public enum ProjectAccess { None = 0, Public = 1, Private = 2 }

public enum AttachmentStorage { None = 0, FileSystem = 1, Database = 2 }

public enum CustomFieldType { Text = 1, DropDownList = 2, Date = 3, RichText = 4, YesNo = 5, UserList = 6 }

public enum CustomFieldDataType { String = 0, Integer = 1, Double = 2, Date = 3, Currency = 4 }

public enum IssueLinkKind { Parent = 0, Related = 1 }

public enum UserCodePurpose { PasswordReset = 1, EmailConfirmation = 2, SignIn = 3, Recovery = 4 }

public enum IssueField
{
    Status, Owner, Priority, AssignedTo, Private, Category, DueDate, Type, Progress, Milestone, Estimation, Resolution, AffectedMilestone,
}

public static class QueryFields
{
    public static readonly IReadOnlyList<string> All =
    [
        "IssueId", "IssueTitle", "IssueDescription", "IssueTypeId", "IssueCategoryId", "IssuePriorityId", "IssueMilestoneId",
        "IssueAffectedMilestoneId", "IssueStatusId", "IssueAssignedUserId", "IssueOwnerUserId", "IssueCreatorUserId", "IssueResolutionId",
        "IssueDueDate", "IssueProgress", "IssueEstimation", "IssueVotes", "TimeLogged", "DateCreated", "LastUpdate", "DateCreatedAsDate",
        "LastUpdateAsDate",
    ];
}
