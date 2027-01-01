-- one-time codes: password reset, email confirmation, emailed sign-in codes and recovery codes
CREATE TABLE dbo.UserCodes (
    Id int IDENTITY NOT NULL CONSTRAINT PK_UserCodes PRIMARY KEY,
    UserId uniqueidentifier NOT NULL CONSTRAINT FK_UserCodes_User REFERENCES dbo.Users (Id),
    -- the values of UserCodePurpose in Domain/FixedLists.cs
    Purpose int NOT NULL CONSTRAINT CK_UserCodes_Purpose CHECK (Purpose BETWEEN 1 AND 4),
    CodeHash varbinary(64) NOT NULL,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_UserCodes_CreatedAt DEFAULT SYSUTCDATETIME(),
    ExpiresAt datetime2(3) NULL,
    WrongTries int NOT NULL CONSTRAINT DF_UserCodes_WrongTries DEFAULT 0,
    -- only a recovery code has no end time
    CONSTRAINT CK_UserCodes_ExpiresAt CHECK (Purpose = 4 OR ExpiresAt IS NOT NULL)
);
CREATE INDEX IX_UserCodes_UserId_Purpose ON dbo.UserCodes (UserId, Purpose);

CREATE TABLE dbo.UserAuthenticators (
    UserId uniqueidentifier NOT NULL CONSTRAINT PK_UserAuthenticators PRIMARY KEY CONSTRAINT FK_UserAuthenticators_User REFERENCES dbo.Users (Id),
    EncryptedKey nvarchar(max) NOT NULL,
    ConfirmedAt datetime2(3) NULL,
    -- a code works once, so a second use of the same time step is refused
    LastTimeStep bigint NULL
);

CREATE TABLE dbo.SecurityLog (
    Id bigint IDENTITY NOT NULL CONSTRAINT PK_SecurityLog PRIMARY KEY,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_SecurityLog_CreatedAt DEFAULT SYSUTCDATETIME(),
    Event varchar(50) NOT NULL,
    -- NULL when the user name is unknown
    UserId uniqueidentifier NULL CONSTRAINT FK_SecurityLog_User REFERENCES dbo.Users (Id),
    ActorId uniqueidentifier NULL CONSTRAINT FK_SecurityLog_Actor REFERENCES dbo.Users (Id),
    Address varchar(45) NULL,
    Detail nvarchar(1000) NULL
);
CREATE INDEX IX_SecurityLog_CreatedAt ON dbo.SecurityLog (CreatedAt);
CREATE INDEX IX_SecurityLog_UserId ON dbo.SecurityLog (UserId);
