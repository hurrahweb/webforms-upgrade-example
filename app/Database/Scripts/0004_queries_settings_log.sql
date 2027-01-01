CREATE TABLE dbo.Queries (
    Id int IDENTITY NOT NULL CONSTRAINT PK_Queries PRIMARY KEY,
    ProjectId int NOT NULL CONSTRAINT FK_Queries_Project REFERENCES dbo.Projects (Id) ON DELETE CASCADE,
    UserId uniqueidentifier NOT NULL CONSTRAINT FK_Queries_User REFERENCES dbo.Users (Id),
    Name nvarchar(255) NOT NULL,
    IsPublic bit NOT NULL CONSTRAINT DF_Queries_IsPublic DEFAULT 0
);
CREATE INDEX IX_Queries_ProjectId ON dbo.Queries (ProjectId);

CREATE TABLE dbo.QueryClauses (
    Id int IDENTITY NOT NULL CONSTRAINT PK_QueryClauses PRIMARY KEY,
    QueryId int NOT NULL CONSTRAINT FK_QueryClauses_Query REFERENCES dbo.Queries (Id) ON DELETE CASCADE,
    JoinOperator nvarchar(50) NOT NULL,
    -- a name of QueryFields in Domain/FixedLists.cs, the name of a custom field, or empty for a lone bracket
    Field nvarchar(50) NOT NULL,
    Comparison nvarchar(50) NOT NULL,
    Value nvarchar(50) NOT NULL,
    DataType int NOT NULL,
    CustomFieldId int NULL CONSTRAINT FK_QueryClauses_CustomField REFERENCES dbo.CustomFields (Id),
    CONSTRAINT CK_QueryClauses_Field CHECK (CustomFieldId IS NOT NULL OR Field IN ('', 'IssueId', 'IssueTitle', 'IssueDescription',
        'IssueTypeId', 'IssueCategoryId', 'IssuePriorityId', 'IssueMilestoneId', 'IssueAffectedMilestoneId', 'IssueStatusId',
        'IssueAssignedUserId', 'IssueOwnerUserId', 'IssueCreatorUserId', 'IssueResolutionId', 'IssueDueDate', 'IssueProgress',
        'IssueEstimation', 'IssueVotes', 'TimeLogged', 'DateCreated', 'LastUpdate', 'DateCreatedAsDate', 'LastUpdateAsDate'))
);
CREATE INDEX IX_QueryClauses_QueryId ON dbo.QueryClauses (QueryId);
CREATE INDEX IX_QueryClauses_CustomFieldId ON dbo.QueryClauses (CustomFieldId);

-- a setting without a row has the default value of Domain/SettingDefaults.cs
CREATE TABLE dbo.Settings (
    Name nvarchar(50) NOT NULL CONSTRAINT PK_Settings PRIMARY KEY,
    -- the values of secret settings are encrypted
    Value nvarchar(max) NULL
);

CREATE TABLE dbo.Log (
    Id int IDENTITY NOT NULL CONSTRAINT PK_Log PRIMARY KEY,
    CreatedAt datetime2(3) NOT NULL,
    Level nvarchar(50) NOT NULL,
    Logger nvarchar(255) NOT NULL,
    Thread nvarchar(255) NOT NULL,
    UserName nvarchar(50) NOT NULL,
    Message nvarchar(max) NOT NULL,
    Exception nvarchar(max) NULL
);
CREATE INDEX IX_Log_CreatedAt ON dbo.Log (CreatedAt);
