CREATE TABLE dbo.Users (
    Id uniqueidentifier NOT NULL CONSTRAINT PK_Users PRIMARY KEY CONSTRAINT DF_Users_Id DEFAULT NEWSEQUENTIALID(),
    UserName nvarchar(50) NOT NULL CONSTRAINT UQ_Users_UserName UNIQUE,
    FirstName nvarchar(100) NULL,
    LastName nvarchar(100) NULL,
    DisplayName nvarchar(100) NOT NULL,
    Email nvarchar(256) NULL,
    -- NULL means that nobody can sign in with a password
    PasswordHash nvarchar(256) NULL,
    -- only for a hash from the old app, until the first sign-in replaces it
    OldPasswordSalt nvarchar(128) NULL,
    SecurityStamp uniqueidentifier NOT NULL CONSTRAINT DF_Users_SecurityStamp DEFAULT NEWID(),
    IsApproved bit NOT NULL CONSTRAINT DF_Users_IsApproved DEFAULT 0,
    -- 9999-12-31 means locked until a super user unlocks it
    LockedUntil datetime2(3) NULL,
    FailedPasswords int NOT NULL CONSTRAINT DF_Users_FailedPasswords DEFAULT 0,
    FirstFailedPasswordAt datetime2(3) NULL,
    WantsEmail bit NOT NULL CONSTRAINT DF_Users_WantsEmail DEFAULT 1,
    IssuePageSize int NOT NULL CONSTRAINT DF_Users_IssuePageSize DEFAULT 10,
    IssueColumns nvarchar(255) NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT SYSUTCDATETIME(),
    LastSignInAt datetime2(3) NULL,
    LastActivityAt datetime2(3) NULL,
    PasswordChangedAt datetime2(3) NULL,
    -- a deleted user stays in the table, so that their work keeps its author
    DeletedAt datetime2(3) NULL
);
CREATE INDEX IX_Users_Email ON dbo.Users (Email);
