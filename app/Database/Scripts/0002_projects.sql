CREATE TABLE dbo.Projects (
    Id int IDENTITY NOT NULL CONSTRAINT PK_Projects PRIMARY KEY,
    Name nvarchar(50) NOT NULL,
    Code nvarchar(50) NOT NULL,
    Description nvarchar(max) NOT NULL,
    AccessType int NOT NULL CONSTRAINT CK_Projects_AccessType CHECK (AccessType IN (0, 1, 2)),
    IsDisabled bit NOT NULL CONSTRAINT DF_Projects_IsDisabled DEFAULT 0,
    ManagerId uniqueidentifier NOT NULL CONSTRAINT FK_Projects_Manager REFERENCES dbo.Users (Id),
    CreatedById uniqueidentifier NOT NULL CONSTRAINT FK_Projects_CreatedBy REFERENCES dbo.Users (Id),
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Projects_CreatedAt DEFAULT SYSUTCDATETIME(),
    AllowsAttachments bit NOT NULL CONSTRAINT DF_Projects_AllowsAttachments DEFAULT 1,
    AttachmentStorage int NOT NULL CONSTRAINT CK_Projects_AttachmentStorage CHECK (AttachmentStorage IN (0, 1, 2)),
    UploadFolder nvarchar(256) NOT NULL,
    AllowsVoting bit NOT NULL CONSTRAINT DF_Projects_AllowsVoting DEFAULT 1,
    ImageContent varbinary(max) NULL,
    ImageName nvarchar(150) NULL,
    ImageContentType nvarchar(50) NULL
);

CREATE TABLE dbo.ProjectMembers (
    ProjectId int NOT NULL CONSTRAINT FK_ProjectMembers_Project REFERENCES dbo.Projects (Id) ON DELETE CASCADE,
    UserId uniqueidentifier NOT NULL CONSTRAINT FK_ProjectMembers_User REFERENCES dbo.Users (Id),
    IssueColumns nvarchar(255) NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_ProjectMembers_CreatedAt DEFAULT SYSUTCDATETIME(),
    CONSTRAINT PK_ProjectMembers PRIMARY KEY (ProjectId, UserId)
);
CREATE INDEX IX_ProjectMembers_UserId ON dbo.ProjectMembers (UserId);

CREATE TABLE dbo.ProjectSubscriptions (
    ProjectId int NOT NULL CONSTRAINT FK_ProjectSubscriptions_Project REFERENCES dbo.Projects (Id) ON DELETE CASCADE,
    UserId uniqueidentifier NOT NULL CONSTRAINT FK_ProjectSubscriptions_User REFERENCES dbo.Users (Id),
    CONSTRAINT PK_ProjectSubscriptions PRIMARY KEY (ProjectId, UserId)
);
CREATE INDEX IX_ProjectSubscriptions_UserId ON dbo.ProjectSubscriptions (UserId);

CREATE TABLE dbo.Roles (
    Id int IDENTITY NOT NULL CONSTRAINT PK_Roles PRIMARY KEY,
    -- NULL for the role that covers the whole site
    ProjectId int NULL CONSTRAINT FK_Roles_Project REFERENCES dbo.Projects (Id) ON DELETE CASCADE,
    Name nvarchar(256) NOT NULL,
    Description nvarchar(256) NOT NULL,
    IsAutoAssigned bit NOT NULL CONSTRAINT DF_Roles_IsAutoAssigned DEFAULT 0,
    RequiresSecondStep bit NOT NULL CONSTRAINT DF_Roles_RequiresSecondStep DEFAULT 0
);
CREATE INDEX IX_Roles_ProjectId ON dbo.Roles (ProjectId);

CREATE TABLE dbo.RolePermissions (
    RoleId int NOT NULL CONSTRAINT FK_RolePermissions_Role REFERENCES dbo.Roles (Id) ON DELETE CASCADE,
    -- the values of Domain/Permission.cs
    PermissionId int NOT NULL CONSTRAINT CK_RolePermissions_PermissionId CHECK (PermissionId BETWEEN 1 AND 29 OR PermissionId IN (31, 32)),
    CONSTRAINT PK_RolePermissions PRIMARY KEY (RoleId, PermissionId)
);

CREATE TABLE dbo.UserRoles (
    UserId uniqueidentifier NOT NULL CONSTRAINT FK_UserRoles_User REFERENCES dbo.Users (Id),
    RoleId int NOT NULL CONSTRAINT FK_UserRoles_Role REFERENCES dbo.Roles (Id) ON DELETE CASCADE,
    CONSTRAINT PK_UserRoles PRIMARY KEY (UserId, RoleId)
);
CREATE INDEX IX_UserRoles_RoleId ON dbo.UserRoles (RoleId);

CREATE TABLE dbo.Categories (
    Id int IDENTITY NOT NULL CONSTRAINT PK_Categories PRIMARY KEY,
    ProjectId int NOT NULL CONSTRAINT FK_Categories_Project REFERENCES dbo.Projects (Id) ON DELETE CASCADE,
    ParentId int NULL CONSTRAINT FK_Categories_Parent REFERENCES dbo.Categories (Id),
    Name nvarchar(100) NOT NULL,
    IsDisabled bit NOT NULL CONSTRAINT DF_Categories_IsDisabled DEFAULT 0
);
CREATE INDEX IX_Categories_ProjectId ON dbo.Categories (ProjectId);
CREATE INDEX IX_Categories_ParentId ON dbo.Categories (ParentId);

CREATE TABLE dbo.Statuses (
    Id int IDENTITY NOT NULL CONSTRAINT PK_Statuses PRIMARY KEY,
    ProjectId int NOT NULL CONSTRAINT FK_Statuses_Project REFERENCES dbo.Projects (Id) ON DELETE CASCADE,
    Name nvarchar(50) NOT NULL,
    ImageName nvarchar(50) NOT NULL,
    SortOrder int NOT NULL,
    IsClosed bit NOT NULL
);
CREATE INDEX IX_Statuses_ProjectId ON dbo.Statuses (ProjectId);

CREATE TABLE dbo.Priorities (
    Id int IDENTITY NOT NULL CONSTRAINT PK_Priorities PRIMARY KEY,
    ProjectId int NOT NULL CONSTRAINT FK_Priorities_Project REFERENCES dbo.Projects (Id) ON DELETE CASCADE,
    Name nvarchar(50) NOT NULL,
    ImageName nvarchar(50) NOT NULL,
    SortOrder int NOT NULL
);
CREATE INDEX IX_Priorities_ProjectId ON dbo.Priorities (ProjectId);

CREATE TABLE dbo.IssueTypes (
    Id int IDENTITY NOT NULL CONSTRAINT PK_IssueTypes PRIMARY KEY,
    ProjectId int NOT NULL CONSTRAINT FK_IssueTypes_Project REFERENCES dbo.Projects (Id) ON DELETE CASCADE,
    Name nvarchar(50) NOT NULL,
    ImageName nvarchar(50) NOT NULL,
    SortOrder int NOT NULL
);
CREATE INDEX IX_IssueTypes_ProjectId ON dbo.IssueTypes (ProjectId);

CREATE TABLE dbo.Resolutions (
    Id int IDENTITY NOT NULL CONSTRAINT PK_Resolutions PRIMARY KEY,
    ProjectId int NOT NULL CONSTRAINT FK_Resolutions_Project REFERENCES dbo.Projects (Id) ON DELETE CASCADE,
    Name nvarchar(50) NOT NULL,
    ImageName nvarchar(50) NOT NULL,
    SortOrder int NOT NULL
);
CREATE INDEX IX_Resolutions_ProjectId ON dbo.Resolutions (ProjectId);

CREATE TABLE dbo.Milestones (
    Id int IDENTITY NOT NULL CONSTRAINT PK_Milestones PRIMARY KEY,
    ProjectId int NOT NULL CONSTRAINT FK_Milestones_Project REFERENCES dbo.Projects (Id) ON DELETE CASCADE,
    Name nvarchar(50) NOT NULL,
    ImageName nvarchar(50) NOT NULL,
    SortOrder int NOT NULL,
    DueDate date NULL,
    ReleaseDate date NULL,
    Notes nvarchar(max) NULL,
    IsCompleted bit NOT NULL CONSTRAINT DF_Milestones_IsCompleted DEFAULT 0,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Milestones_CreatedAt DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_Milestones_ProjectId ON dbo.Milestones (ProjectId);

CREATE TABLE dbo.CustomFields (
    Id int IDENTITY NOT NULL CONSTRAINT PK_CustomFields PRIMARY KEY,
    ProjectId int NOT NULL CONSTRAINT FK_CustomFields_Project REFERENCES dbo.Projects (Id) ON DELETE CASCADE,
    Name nvarchar(50) NOT NULL,
    -- the values of CustomFieldType and CustomFieldDataType in Domain/FixedLists.cs
    FieldType int NOT NULL CONSTRAINT CK_CustomFields_FieldType CHECK (FieldType BETWEEN 1 AND 6),
    DataType int NOT NULL CONSTRAINT CK_CustomFields_DataType CHECK (DataType BETWEEN 0 AND 4),
    IsRequired bit NOT NULL
);
CREATE INDEX IX_CustomFields_ProjectId ON dbo.CustomFields (ProjectId);

CREATE TABLE dbo.CustomFieldOptions (
    Id int IDENTITY NOT NULL CONSTRAINT PK_CustomFieldOptions PRIMARY KEY,
    CustomFieldId int NOT NULL CONSTRAINT FK_CustomFieldOptions_CustomField REFERENCES dbo.CustomFields (Id) ON DELETE CASCADE,
    Name nvarchar(255) NOT NULL,
    Value nvarchar(255) NOT NULL,
    SortOrder int NOT NULL CONSTRAINT DF_CustomFieldOptions_SortOrder DEFAULT 0
);
CREATE INDEX IX_CustomFieldOptions_CustomFieldId ON dbo.CustomFieldOptions (CustomFieldId);

-- the values that a new issue starts with
CREATE TABLE dbo.ProjectDefaults (
    ProjectId int NOT NULL CONSTRAINT PK_ProjectDefaults PRIMARY KEY CONSTRAINT FK_ProjectDefaults_Project REFERENCES dbo.Projects (Id) ON DELETE CASCADE,
    TypeId int NULL CONSTRAINT FK_ProjectDefaults_Type REFERENCES dbo.IssueTypes (Id),
    StatusId int NULL CONSTRAINT FK_ProjectDefaults_Status REFERENCES dbo.Statuses (Id),
    PriorityId int NULL CONSTRAINT FK_ProjectDefaults_Priority REFERENCES dbo.Priorities (Id),
    CategoryId int NULL CONSTRAINT FK_ProjectDefaults_Category REFERENCES dbo.Categories (Id),
    MilestoneId int NULL CONSTRAINT FK_ProjectDefaults_Milestone REFERENCES dbo.Milestones (Id),
    AffectedMilestoneId int NULL CONSTRAINT FK_ProjectDefaults_AffectedMilestone REFERENCES dbo.Milestones (Id),
    ResolutionId int NULL CONSTRAINT FK_ProjectDefaults_Resolution REFERENCES dbo.Resolutions (Id),
    OwnerId uniqueidentifier NULL CONSTRAINT FK_ProjectDefaults_Owner REFERENCES dbo.Users (Id),
    AssignedToId uniqueidentifier NULL CONSTRAINT FK_ProjectDefaults_AssignedTo REFERENCES dbo.Users (Id),
    IsPrivate bit NULL,
    DueInDays int NULL,
    Progress int NULL,
    Estimation decimal(5, 2) NULL,
    NotifiesOwner bit NOT NULL CONSTRAINT DF_ProjectDefaults_NotifiesOwner DEFAULT 1,
    NotifiesAssignedTo bit NOT NULL CONSTRAINT DF_ProjectDefaults_NotifiesAssignedTo DEFAULT 1
);

-- which fields a project shows on an issue
CREATE TABLE dbo.ProjectFields (
    ProjectId int NOT NULL CONSTRAINT FK_ProjectFields_Project REFERENCES dbo.Projects (Id) ON DELETE CASCADE,
    -- the names of IssueField in Domain/FixedLists.cs
    Field varchar(20) NOT NULL CONSTRAINT CK_ProjectFields_Field CHECK (Field IN ('Status', 'Owner', 'Priority', 'AssignedTo', 'Private',
        'Category', 'DueDate', 'Type', 'Progress', 'Milestone', 'Estimation', 'Resolution', 'AffectedMilestone')),
    ShownOnNew bit NOT NULL,
    ShownOnExisting bit NOT NULL,
    CONSTRAINT PK_ProjectFields PRIMARY KEY (ProjectId, Field)
);
