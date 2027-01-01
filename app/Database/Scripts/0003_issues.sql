CREATE TABLE dbo.Issues (
    Id int IDENTITY NOT NULL CONSTRAINT PK_Issues PRIMARY KEY,
    ProjectId int NOT NULL CONSTRAINT FK_Issues_Project REFERENCES dbo.Projects (Id) ON DELETE CASCADE,
    Title nvarchar(500) NOT NULL,
    Description nvarchar(max) NOT NULL,
    TypeId int NULL CONSTRAINT FK_Issues_Type REFERENCES dbo.IssueTypes (Id),
    StatusId int NULL CONSTRAINT FK_Issues_Status REFERENCES dbo.Statuses (Id),
    PriorityId int NULL CONSTRAINT FK_Issues_Priority REFERENCES dbo.Priorities (Id),
    CategoryId int NULL CONSTRAINT FK_Issues_Category REFERENCES dbo.Categories (Id),
    MilestoneId int NULL CONSTRAINT FK_Issues_Milestone REFERENCES dbo.Milestones (Id),
    AffectedMilestoneId int NULL CONSTRAINT FK_Issues_AffectedMilestone REFERENCES dbo.Milestones (Id),
    ResolutionId int NULL CONSTRAINT FK_Issues_Resolution REFERENCES dbo.Resolutions (Id),
    CreatedById uniqueidentifier NOT NULL CONSTRAINT FK_Issues_CreatedBy REFERENCES dbo.Users (Id),
    AssignedToId uniqueidentifier NULL CONSTRAINT FK_Issues_AssignedTo REFERENCES dbo.Users (Id),
    OwnerId uniqueidentifier NULL CONSTRAINT FK_Issues_Owner REFERENCES dbo.Users (Id),
    UpdatedById uniqueidentifier NOT NULL CONSTRAINT FK_Issues_UpdatedBy REFERENCES dbo.Users (Id),
    DueDate date NULL,
    IsPrivate bit NOT NULL CONSTRAINT DF_Issues_IsPrivate DEFAULT 0,
    Estimation decimal(5, 2) NOT NULL CONSTRAINT DF_Issues_Estimation DEFAULT 0,
    Progress int NOT NULL CONSTRAINT DF_Issues_Progress DEFAULT 0,
    IsDeleted bit NOT NULL CONSTRAINT DF_Issues_IsDeleted DEFAULT 0,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Issues_CreatedAt DEFAULT SYSUTCDATETIME(),
    UpdatedAt datetime2(3) NOT NULL CONSTRAINT DF_Issues_UpdatedAt DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_Issues_ProjectId_StatusId ON dbo.Issues (ProjectId, StatusId) INCLUDE (IsDeleted, IsPrivate);
CREATE INDEX IX_Issues_MilestoneId ON dbo.Issues (MilestoneId);
CREATE INDEX IX_Issues_AssignedToId ON dbo.Issues (AssignedToId);
CREATE INDEX IX_Issues_OwnerId ON dbo.Issues (OwnerId);
CREATE INDEX IX_Issues_CreatedById ON dbo.Issues (CreatedById);

CREATE TABLE dbo.Comments (
    Id int IDENTITY NOT NULL CONSTRAINT PK_Comments PRIMARY KEY,
    IssueId int NOT NULL CONSTRAINT FK_Comments_Issue REFERENCES dbo.Issues (Id) ON DELETE CASCADE,
    UserId uniqueidentifier NOT NULL CONSTRAINT FK_Comments_User REFERENCES dbo.Users (Id),
    Text nvarchar(max) NOT NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Comments_CreatedAt DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_Comments_IssueId ON dbo.Comments (IssueId);

CREATE TABLE dbo.Attachments (
    Id int IDENTITY NOT NULL CONSTRAINT PK_Attachments PRIMARY KEY,
    IssueId int NOT NULL CONSTRAINT FK_Attachments_Issue REFERENCES dbo.Issues (Id) ON DELETE CASCADE,
    UserId uniqueidentifier NOT NULL CONSTRAINT FK_Attachments_User REFERENCES dbo.Users (Id),
    -- the name that a user sees
    Name nvarchar(250) NOT NULL,
    -- the name on disk, or NULL when Content holds the file
    DiskName nvarchar(250) NULL,
    Content varbinary(max) NULL,
    Description nvarchar(80) NOT NULL,
    Size int NOT NULL,
    ContentType nvarchar(50) NOT NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Attachments_CreatedAt DEFAULT SYSUTCDATETIME(),
    CONSTRAINT CK_Attachments_OnePlace CHECK (CASE WHEN DiskName IS NULL THEN 0 ELSE 1 END + CASE WHEN Content IS NULL THEN 0 ELSE 1 END = 1)
);
CREATE INDEX IX_Attachments_IssueId ON dbo.Attachments (IssueId);

CREATE TABLE dbo.IssueHistory (
    Id int IDENTITY NOT NULL CONSTRAINT PK_IssueHistory PRIMARY KEY,
    IssueId int NOT NULL CONSTRAINT FK_IssueHistory_Issue REFERENCES dbo.Issues (Id) ON DELETE CASCADE,
    UserId uniqueidentifier NOT NULL CONSTRAINT FK_IssueHistory_User REFERENCES dbo.Users (Id),
    Field nvarchar(50) NOT NULL,
    OldValue nvarchar(50) NOT NULL,
    NewValue nvarchar(50) NOT NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_IssueHistory_CreatedAt DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_IssueHistory_IssueId ON dbo.IssueHistory (IssueId);

CREATE TABLE dbo.IssueVotes (
    IssueId int NOT NULL CONSTRAINT FK_IssueVotes_Issue REFERENCES dbo.Issues (Id) ON DELETE CASCADE,
    UserId uniqueidentifier NOT NULL CONSTRAINT FK_IssueVotes_User REFERENCES dbo.Users (Id),
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_IssueVotes_CreatedAt DEFAULT SYSUTCDATETIME(),
    CONSTRAINT PK_IssueVotes PRIMARY KEY (IssueId, UserId)
);

CREATE TABLE dbo.IssueSubscriptions (
    IssueId int NOT NULL CONSTRAINT FK_IssueSubscriptions_Issue REFERENCES dbo.Issues (Id) ON DELETE CASCADE,
    UserId uniqueidentifier NOT NULL CONSTRAINT FK_IssueSubscriptions_User REFERENCES dbo.Users (Id),
    CONSTRAINT PK_IssueSubscriptions PRIMARY KEY (IssueId, UserId)
);
CREATE INDEX IX_IssueSubscriptions_UserId ON dbo.IssueSubscriptions (UserId);

CREATE TABLE dbo.IssueRevisions (
    Id int IDENTITY NOT NULL CONSTRAINT PK_IssueRevisions PRIMARY KEY,
    IssueId int NOT NULL CONSTRAINT FK_IssueRevisions_Issue REFERENCES dbo.Issues (Id) ON DELETE CASCADE,
    Revision int NOT NULL,
    Repository nvarchar(400) NOT NULL,
    Author nvarchar(100) NOT NULL,
    -- text, because the tool that sends it chooses the format
    RevisionDate nvarchar(100) NOT NULL,
    Message nvarchar(max) NOT NULL,
    Branch nvarchar(255) NULL,
    Changeset nvarchar(100) NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_IssueRevisions_CreatedAt DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_IssueRevisions_IssueId ON dbo.IssueRevisions (IssueId);

CREATE TABLE dbo.TimeEntries (
    Id int IDENTITY NOT NULL CONSTRAINT PK_TimeEntries PRIMARY KEY,
    IssueId int NOT NULL CONSTRAINT FK_TimeEntries_Issue REFERENCES dbo.Issues (Id) ON DELETE CASCADE,
    UserId uniqueidentifier NOT NULL CONSTRAINT FK_TimeEntries_User REFERENCES dbo.Users (Id),
    WorkDate date NOT NULL,
    Hours decimal(4, 2) NOT NULL,
    CommentId int NULL CONSTRAINT FK_TimeEntries_Comment REFERENCES dbo.Comments (Id)
);
CREATE INDEX IX_TimeEntries_IssueId ON dbo.TimeEntries (IssueId);
CREATE INDEX IX_TimeEntries_CommentId ON dbo.TimeEntries (CommentId);

CREATE TABLE dbo.IssueLinks (
    -- for a parent link, the parent
    FromIssueId int NOT NULL CONSTRAINT FK_IssueLinks_From REFERENCES dbo.Issues (Id) ON DELETE CASCADE,
    ToIssueId int NOT NULL CONSTRAINT FK_IssueLinks_To REFERENCES dbo.Issues (Id),
    -- the values of IssueLinkKind in Domain/FixedLists.cs
    Kind int NOT NULL CONSTRAINT CK_IssueLinks_Kind CHECK (Kind IN (0, 1)),
    CONSTRAINT PK_IssueLinks PRIMARY KEY (FromIssueId, ToIssueId, Kind)
);
CREATE INDEX IX_IssueLinks_ToIssueId ON dbo.IssueLinks (ToIssueId);

-- text for every type, because saved queries compare text
CREATE TABLE dbo.CustomFieldValues (
    IssueId int NOT NULL CONSTRAINT FK_CustomFieldValues_Issue REFERENCES dbo.Issues (Id) ON DELETE CASCADE,
    CustomFieldId int NOT NULL CONSTRAINT FK_CustomFieldValues_CustomField REFERENCES dbo.CustomFields (Id),
    Value nvarchar(max) NOT NULL,
    CONSTRAINT PK_CustomFieldValues PRIMARY KEY (IssueId, CustomFieldId)
);
CREATE INDEX IX_CustomFieldValues_CustomFieldId ON dbo.CustomFieldValues (CustomFieldId);
