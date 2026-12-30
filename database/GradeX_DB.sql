IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [Permissions] (
        [Id] int NOT NULL,
        [Code] nvarchar(100) NOT NULL,
        [Module] nvarchar(50) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Description] nvarchar(300) NOT NULL,
        CONSTRAINT [PK_Permissions] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [Roles] (
        [Id] int NOT NULL IDENTITY(1000, 1),
        [Name] nvarchar(100) NOT NULL,
        [Description] nvarchar(300) NULL,
        [IsSystem] bit NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Roles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [Users] (
        [Id] int NOT NULL IDENTITY,
        [Username] nvarchar(50) NOT NULL,
        [FullName] nvarchar(150) NOT NULL,
        [Email] nvarchar(256) NOT NULL,
        [PhoneNumber] nvarchar(20) NULL,
        [PasswordHash] nvarchar(500) NOT NULL,
        [MustChangePassword] bit NOT NULL,
        [PasswordChangedAt] datetime2(3) NULL,
        [FailedLoginCount] int NOT NULL,
        [LockoutEndAt] datetime2(3) NULL,
        [LastLoginAt] datetime2(3) NULL,
        [MfaEnabled] bit NOT NULL,
        [MfaSecretEncrypted] nvarchar(500) NULL,
        [MfaLastUsedStep] bigint NULL,
        [SecurityStamp] uniqueidentifier NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [RolePermissions] (
        [RoleId] int NOT NULL,
        [PermissionId] int NOT NULL,
        CONSTRAINT [PK_RolePermissions] PRIMARY KEY ([RoleId], [PermissionId]),
        CONSTRAINT [FK_RolePermissions_Permissions_PermissionId] FOREIGN KEY ([PermissionId]) REFERENCES [Permissions] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_RolePermissions_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [AuditLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [OccurredAt] datetime2(3) NOT NULL,
        [Action] nvarchar(60) NOT NULL,
        [Succeeded] bit NOT NULL,
        [ActorUserId] int NULL,
        [ActorName] nvarchar(100) NULL,
        [TargetUserId] int NULL,
        [EntityType] nvarchar(60) NULL,
        [EntityId] nvarchar(60) NULL,
        [Description] nvarchar(500) NOT NULL,
        [Details] nvarchar(max) NULL,
        [IpAddress] nvarchar(45) NULL,
        [UserAgent] nvarchar(300) NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AuditLogs_Users_ActorUserId] FOREIGN KEY ([ActorUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AuditLogs_Users_TargetUserId] FOREIGN KEY ([TargetUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [MfaRecoveryCodes] (
        [Id] bigint NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [CodeHash] nvarchar(64) NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [UsedAt] datetime2(3) NULL,
        CONSTRAINT [PK_MfaRecoveryCodes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MfaRecoveryCodes_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [PasswordResetTokens] (
        [Id] bigint NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [TokenHash] nvarchar(64) NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [ExpiresAt] datetime2(3) NOT NULL,
        [UsedAt] datetime2(3) NULL,
        CONSTRAINT [PK_PasswordResetTokens] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PasswordResetTokens_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [UserRoles] (
        [UserId] int NOT NULL,
        [RoleId] int NOT NULL,
        [AssignedAt] datetime2(3) NOT NULL,
        [AssignedBy] int NULL,
        CONSTRAINT [PK_UserRoles] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_UserRoles_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_UserRoles_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [UserSessions] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] int NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [ExpiresAt] datetime2(3) NOT NULL,
        [RevokedAt] datetime2(3) NULL,
        [RevokedReason] nvarchar(200) NULL,
        [IpAddress] nvarchar(45) NULL,
        [UserAgent] nvarchar(300) NULL,
        CONSTRAINT [PK_UserSessions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_UserSessions_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE TABLE [RefreshTokens] (
        [Id] bigint NOT NULL IDENTITY,
        [SessionId] uniqueidentifier NOT NULL,
        [TokenHash] nvarchar(64) NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [ExpiresAt] datetime2(3) NOT NULL,
        [UsedAt] datetime2(3) NULL,
        CONSTRAINT [PK_RefreshTokens] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RefreshTokens_UserSessions_SessionId] FOREIGN KEY ([SessionId]) REFERENCES [UserSessions] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] ON;
    EXEC(N'INSERT INTO [Permissions] ([Id], [Code], [Description], [Module], [Name])
    VALUES (1, N''Dashboard.View'', N''Open the dashboard and its summary figures.'', N''Dashboard'', N''View dashboard''),
    (2, N''Users.View'', N''Search the user list and open user details.'', N''Users'', N''View users''),
    (3, N''Users.Create'', N''Add new user accounts.'', N''Users'', N''Create users''),
    (4, N''Users.Edit'', N''Change names, email addresses and phone numbers.'', N''Users'', N''Edit users''),
    (5, N''Users.ChangeStatus'', N''Enable, disable and unlock accounts.'', N''Users'', N''Activate or deactivate users''),
    (6, N''Users.ResetPassword'', N''Issue a temporary password to a user.'', N''Users'', N''Reset passwords''),
    (7, N''Users.AssignRoles'', N''Change which roles a user holds.'', N''Users'', N''Assign roles''),
    (8, N''Users.ResetMfa'', N''Remove a user''''s authenticator so they can enroll again.'', N''Users'', N''Reset authenticator''),
    (9, N''Users.ViewActivity'', N''See the audit trail of an individual user.'', N''Users'', N''View user activity''),
    (10, N''Roles.View'', N''See roles and the permissions they grant.'', N''Roles'', N''View roles''),
    (11, N''Roles.Manage'', N''Add roles and change their name or status.'', N''Roles'', N''Create and edit roles''),
    (12, N''Roles.ManagePermissions'', N''Grant or remove permissions on a role.'', N''Roles'', N''Change role permissions''),
    (13, N''AuditLogs.View'', N''Search the full audit trail.'', N''Audit'', N''View audit log'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'CreatedAt', N'CreatedBy', N'Description', N'IsActive', N'IsSystem', N'Name', N'UpdatedAt', N'UpdatedBy') AND [object_id] = OBJECT_ID(N'[Roles]'))
        SET IDENTITY_INSERT [Roles] ON;
    EXEC(N'INSERT INTO [Roles] ([Id], [CreatedAt], [CreatedBy], [Description], [IsActive], [IsSystem], [Name], [UpdatedAt], [UpdatedBy])
    VALUES (1, ''2026-01-01T00:00:00.000Z'', NULL, N''Full control of the system, including security settings.'', CAST(1 AS bit), CAST(1 AS bit), N''Super Admin'', NULL, NULL),
    (2, ''2026-01-01T00:00:00.000Z'', NULL, N''Manages examinations and staff accounts.'', CAST(1 AS bit), CAST(1 AS bit), N''Exam Admin'', NULL, NULL),
    (3, ''2026-01-01T00:00:00.000Z'', NULL, N''Scans and verifies physical answer books.'', CAST(1 AS bit), CAST(1 AS bit), N''Scanning Operator'', NULL, NULL),
    (4, ''2026-01-01T00:00:00.000Z'', NULL, N''Evaluates assigned answers and awards marks.'', CAST(1 AS bit), CAST(1 AS bit), N''Examiner'', NULL, NULL),
    (5, ''2026-01-01T00:00:00.000Z'', NULL, N''Reviews and moderates examiner marks.'', CAST(1 AS bit), CAST(1 AS bit), N''Head Examiner / Moderator'', NULL, NULL),
    (6, ''2026-01-01T00:00:00.000Z'', NULL, N''Views own published results.'', CAST(1 AS bit), CAST(1 AS bit), N''Student'', NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'CreatedAt', N'CreatedBy', N'Description', N'IsActive', N'IsSystem', N'Name', N'UpdatedAt', N'UpdatedBy') AND [object_id] = OBJECT_ID(N'[Roles]'))
        SET IDENTITY_INSERT [Roles] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] ON;
    EXEC(N'INSERT INTO [RolePermissions] ([PermissionId], [RoleId])
    VALUES (1, 1),
    (2, 1),
    (3, 1),
    (4, 1),
    (5, 1),
    (6, 1),
    (7, 1),
    (8, 1),
    (9, 1),
    (10, 1),
    (11, 1),
    (12, 1),
    (13, 1),
    (1, 2),
    (2, 2),
    (3, 2),
    (4, 2),
    (5, 2),
    (6, 2),
    (7, 2),
    (9, 2),
    (10, 2),
    (1, 3),
    (1, 4),
    (1, 5)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_Action_OccurredAt] ON [AuditLogs] ([Action], [OccurredAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_ActorUserId] ON [AuditLogs] ([ActorUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_OccurredAt] ON [AuditLogs] ([OccurredAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_TargetUserId] ON [AuditLogs] ([TargetUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MfaRecoveryCodes_UserId_CodeHash] ON [MfaRecoveryCodes] ([UserId], [CodeHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PasswordResetTokens_TokenHash] ON [PasswordResetTokens] ([TokenHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_PasswordResetTokens_UserId] ON [PasswordResetTokens] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Permissions_Code] ON [Permissions] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_RefreshTokens_SessionId] ON [RefreshTokens] ([SessionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE UNIQUE INDEX [IX_RefreshTokens_TokenHash] ON [RefreshTokens] ([TokenHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_RolePermissions_PermissionId] ON [RolePermissions] ([PermissionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_Roles_IsActive] ON [Roles] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Roles_Name] ON [Roles] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_UserRoles_RoleId] ON [UserRoles] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Users_Email] ON [Users] ([Email]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_Users_FullName] ON [Users] ([FullName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_Users_IsActive] ON [Users] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Users_Username] ON [Users] ([Username]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_UserSessions_ExpiresAt] ON [UserSessions] ([ExpiresAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    CREATE INDEX [IX_UserSessions_UserId_RevokedAt] ON [UserSessions] ([UserId], [RevokedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_AuditLogs_Immutable] ON [dbo].[AuditLogs] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        THROW 51000, ''Audit logs cannot be changed or deleted.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217133021_InitialIdentityAndAudit'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217133021_InitialIdentityAndAudit', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151143_SuperAdminOnlyCreatesUsers'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 3 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151143_SuperAdminOnlyCreatesUsers'
)
BEGIN
    DELETE FROM [RolePermissions] WHERE [PermissionId] = 3 AND [RoleId] <> 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151143_SuperAdminOnlyCreatesUsers'
)
BEGIN
    EXEC(N'ALTER TABLE [RolePermissions] ADD CONSTRAINT [CK_RolePermissions_SuperAdminOnly] CHECK ([RoleId] = 1 OR [PermissionId] NOT IN (3))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217151143_SuperAdminOnlyCreatesUsers'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217151143_SuperAdminOnlyCreatesUsers', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [AcademicSessions] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(50) NOT NULL,
        [StartDate] date NOT NULL,
        [EndDate] date NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_AcademicSessions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AcademicSessions_Dates] CHECK ([EndDate] > [StartDate])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [Subjects] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [MaximumMarks] decimal(6,2) NOT NULL,
        [PassingMarks] decimal(6,2) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Subjects] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Subjects_Marks] CHECK ([MaximumMarks] > 0 AND [PassingMarks] > 0 AND [PassingMarks] <= [MaximumMarks])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [Technologies] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Technologies] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [Examinations] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [AcademicSessionId] int NOT NULL,
        [StartDate] date NOT NULL,
        [EndDate] date NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [IsRegistrationOpen] bit NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Examinations] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Examinations_Dates] CHECK ([EndDate] >= [StartDate]),
        CONSTRAINT [CK_Examinations_Registration] CHECK ([IsRegistrationOpen] = 0 OR [Status] = 'Scheduled'),
        CONSTRAINT [FK_Examinations_AcademicSessions_AcademicSessionId] FOREIGN KEY ([AcademicSessionId]) REFERENCES [AcademicSessions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [Candidates] (
        [Id] int NOT NULL IDENTITY,
        [RegistrationNumber] nvarchar(30) NOT NULL,
        [FullName] nvarchar(150) NOT NULL,
        [FatherName] nvarchar(150) NULL,
        [TechnologyId] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Candidates] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Candidates_Technologies_TechnologyId] FOREIGN KEY ([TechnologyId]) REFERENCES [Technologies] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [TechnologySubjects] (
        [TechnologyId] int NOT NULL,
        [SubjectId] int NOT NULL,
        CONSTRAINT [PK_TechnologySubjects] PRIMARY KEY ([TechnologyId], [SubjectId]),
        CONSTRAINT [FK_TechnologySubjects_Subjects_SubjectId] FOREIGN KEY ([SubjectId]) REFERENCES [Subjects] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_TechnologySubjects_Technologies_TechnologyId] FOREIGN KEY ([TechnologyId]) REFERENCES [Technologies] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [ExaminationSubjects] (
        [Id] int NOT NULL IDENTITY,
        [ExaminationId] int NOT NULL,
        [TechnologyId] int NOT NULL,
        [SubjectId] int NOT NULL,
        [MaximumMarks] decimal(6,2) NOT NULL,
        [PassingMarks] decimal(6,2) NOT NULL,
        CONSTRAINT [PK_ExaminationSubjects] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ExaminationSubjects_Examinations_ExaminationId] FOREIGN KEY ([ExaminationId]) REFERENCES [Examinations] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_ExaminationSubjects_Subjects_SubjectId] FOREIGN KEY ([SubjectId]) REFERENCES [Subjects] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ExaminationSubjects_Technologies_TechnologyId] FOREIGN KEY ([TechnologyId]) REFERENCES [Technologies] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [OfficialRollNumbers] (
        [Id] int NOT NULL IDENTITY,
        [ExaminationId] int NOT NULL,
        [RollNumber] nvarchar(20) NOT NULL,
        [RegistrationNumber] nvarchar(30) NOT NULL,
        [CandidateName] nvarchar(150) NOT NULL,
        [FatherName] nvarchar(150) NULL,
        [TechnologyId] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_OfficialRollNumbers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_OfficialRollNumbers_Examinations_ExaminationId] FOREIGN KEY ([ExaminationId]) REFERENCES [Examinations] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_OfficialRollNumbers_Technologies_TechnologyId] FOREIGN KEY ([TechnologyId]) REFERENCES [Technologies] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [Papers] (
        [Id] int NOT NULL IDENTITY,
        [ExaminationId] int NOT NULL,
        [SubjectId] int NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [PaperType] nvarchar(30) NOT NULL,
        [ExamDate] date NULL,
        [StartTime] time NULL,
        [DurationMinutes] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Papers] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Papers_Duration] CHECK ([DurationMinutes] > 0),
        CONSTRAINT [FK_Papers_Examinations_ExaminationId] FOREIGN KEY ([ExaminationId]) REFERENCES [Examinations] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Papers_Subjects_SubjectId] FOREIGN KEY ([SubjectId]) REFERENCES [Subjects] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [ExamRegistrations] (
        [Id] int NOT NULL IDENTITY,
        [ExaminationId] int NOT NULL,
        [CandidateId] int NOT NULL,
        [TechnologyId] int NOT NULL,
        [RollNumber] nvarchar(20) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ExamRegistrations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ExamRegistrations_Candidates_CandidateId] FOREIGN KEY ([CandidateId]) REFERENCES [Candidates] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ExamRegistrations_Examinations_ExaminationId] FOREIGN KEY ([ExaminationId]) REFERENCES [Examinations] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ExamRegistrations_Technologies_TechnologyId] FOREIGN KEY ([TechnologyId]) REFERENCES [Technologies] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [PaperVersions] (
        [Id] int NOT NULL IDENTITY,
        [PaperId] int NOT NULL,
        [TotalMarks] decimal(6,2) NOT NULL,
        [Instructions] nvarchar(4000) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        [VersionNumber] int NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [ApprovedAt] datetime2(3) NULL,
        [ApprovedBy] int NULL,
        [ContentUpdatedAt] datetime2(3) NULL,
        CONSTRAINT [PK_PaperVersions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PaperVersions_Papers_PaperId] FOREIGN KEY ([PaperId]) REFERENCES [Papers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [RegistrationSubjects] (
        [Id] int NOT NULL IDENTITY,
        [RegistrationId] int NOT NULL,
        [ExaminationSubjectId] int NOT NULL,
        CONSTRAINT [PK_RegistrationSubjects] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RegistrationSubjects_ExamRegistrations_RegistrationId] FOREIGN KEY ([RegistrationId]) REFERENCES [ExamRegistrations] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_RegistrationSubjects_ExaminationSubjects_ExaminationSubjectId] FOREIGN KEY ([ExaminationSubjectId]) REFERENCES [ExaminationSubjects] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [AnswerKeys] (
        [Id] int NOT NULL IDENTITY,
        [PaperVersionId] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        [VersionNumber] int NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [ApprovedAt] datetime2(3) NULL,
        [ApprovedBy] int NULL,
        [ContentUpdatedAt] datetime2(3) NULL,
        CONSTRAINT [PK_AnswerKeys] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AnswerKeys_PaperVersions_PaperVersionId] FOREIGN KEY ([PaperVersionId]) REFERENCES [PaperVersions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [ExaminerAssignments] (
        [Id] int NOT NULL IDENTITY,
        [ExaminerId] int NOT NULL,
        [PaperVersionId] int NOT NULL,
        [Workload] int NOT NULL,
        [AssignedOn] date NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [LastAllocatedAt] datetime2(3) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ExaminerAssignments] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ExaminerAssignments_Workload] CHECK ([Workload] > 0),
        CONSTRAINT [FK_ExaminerAssignments_PaperVersions_PaperVersionId] FOREIGN KEY ([PaperVersionId]) REFERENCES [PaperVersions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ExaminerAssignments_Users_ExaminerId] FOREIGN KEY ([ExaminerId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [MarkingRubrics] (
        [Id] int NOT NULL IDENTITY,
        [PaperVersionId] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        [VersionNumber] int NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [ApprovedAt] datetime2(3) NULL,
        [ApprovedBy] int NULL,
        [ContentUpdatedAt] datetime2(3) NULL,
        CONSTRAINT [PK_MarkingRubrics] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MarkingRubrics_PaperVersions_PaperVersionId] FOREIGN KEY ([PaperVersionId]) REFERENCES [PaperVersions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [PaperParts] (
        [Id] int NOT NULL IDENTITY,
        [PaperVersionId] int NOT NULL,
        [SortOrder] int NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Instructions] nvarchar(2000) NULL,
        [MaximumMarks] decimal(6,2) NOT NULL,
        [AttemptCount] int NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PaperParts] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PaperParts_Attempt] CHECK ([AttemptCount] IS NULL OR [AttemptCount] > 0),
        CONSTRAINT [FK_PaperParts_PaperVersions_PaperVersionId] FOREIGN KEY ([PaperVersionId]) REFERENCES [PaperVersions] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [AnswerBookAllocations] (
        [Id] int NOT NULL IDENTITY,
        [AssignmentId] int NOT NULL,
        [RegistrationSubjectId] int NOT NULL,
        [PaperId] int NOT NULL,
        [AllocatedAt] datetime2(3) NOT NULL,
        [AllocatedBy] int NULL,
        CONSTRAINT [PK_AnswerBookAllocations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AnswerBookAllocations_ExaminerAssignments_AssignmentId] FOREIGN KEY ([AssignmentId]) REFERENCES [ExaminerAssignments] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AnswerBookAllocations_Papers_PaperId] FOREIGN KEY ([PaperId]) REFERENCES [Papers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerBookAllocations_RegistrationSubjects_RegistrationSubjectId] FOREIGN KEY ([RegistrationSubjectId]) REFERENCES [RegistrationSubjects] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [Questions] (
        [Id] int NOT NULL IDENTITY,
        [PartId] int NOT NULL,
        [ParentId] int NULL,
        [SortOrder] int NOT NULL,
        [Number] nvarchar(10) NOT NULL,
        [Text] nvarchar(4000) NOT NULL,
        [AnswerType] nvarchar(20) NOT NULL,
        [MaximumMarks] decimal(6,2) NOT NULL,
        [IsCompulsory] bit NOT NULL,
        [ChoiceGroup] nvarchar(20) NULL,
        [AttemptCount] int NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Questions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Questions_Attempt] CHECK ([AttemptCount] IS NULL OR [AttemptCount] > 0),
        CONSTRAINT [CK_Questions_Marks] CHECK ([MaximumMarks] > 0),
        CONSTRAINT [FK_Questions_PaperParts_PartId] FOREIGN KEY ([PartId]) REFERENCES [PaperParts] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Questions_Questions_ParentId] FOREIGN KEY ([ParentId]) REFERENCES [Questions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [AnswerKeyItems] (
        [Id] int NOT NULL IDENTITY,
        [AnswerKeyId] int NOT NULL,
        [QuestionId] int NOT NULL,
        [ModelAnswer] nvarchar(max) NOT NULL,
        [AcceptedAlternatives] nvarchar(max) NOT NULL,
        [KeyPoints] nvarchar(max) NOT NULL,
        [NumericalAnswer] decimal(18,6) NULL,
        [Unit] nvarchar(30) NULL,
        [Solution] nvarchar(max) NULL,
        [DiagramRequirements] nvarchar(4000) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_AnswerKeyItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AnswerKeyItems_AnswerKeys_AnswerKeyId] FOREIGN KEY ([AnswerKeyId]) REFERENCES [AnswerKeys] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AnswerKeyItems_Questions_QuestionId] FOREIGN KEY ([QuestionId]) REFERENCES [Questions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [RubricItems] (
        [Id] int NOT NULL IDENTITY,
        [RubricId] int NOT NULL,
        [QuestionId] int NOT NULL,
        [PartialMarkingRules] nvarchar(4000) NULL,
        [AlternativeMethods] nvarchar(max) NOT NULL,
        [CommonMistakes] nvarchar(max) NOT NULL,
        [NumericalTolerance] decimal(18,6) NULL,
        [ToleranceType] nvarchar(20) NOT NULL,
        [PointsUpdatedAt] datetime2(3) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_RubricItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RubricItems_MarkingRubrics_RubricId] FOREIGN KEY ([RubricId]) REFERENCES [MarkingRubrics] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_RubricItems_Questions_QuestionId] FOREIGN KEY ([QuestionId]) REFERENCES [Questions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE TABLE [RubricPoints] (
        [Id] int NOT NULL IDENTITY,
        [RubricItemId] int NOT NULL,
        [SortOrder] int NOT NULL,
        [Description] nvarchar(1000) NOT NULL,
        [Marks] decimal(6,2) NOT NULL,
        CONSTRAINT [PK_RubricPoints] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_RubricPoints_Marks] CHECK ([Marks] > 0),
        CONSTRAINT [FK_RubricPoints_RubricItems_RubricItemId] FOREIGN KEY ([RubricItemId]) REFERENCES [RubricItems] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] ON;
    EXEC(N'INSERT INTO [Permissions] ([Id], [Code], [Description], [Module], [Name])
    VALUES (14, N''Examinations.View'', N''See examinations, their subjects and the date sheet.'', N''Examinations'', N''View examinations''),
    (15, N''Examinations.Manage'', N''Create and edit examinations, subjects, schedule, status and registration.'', N''Examinations'', N''Manage examinations''),
    (16, N''Candidates.View'', N''Search candidates, registrations and roll numbers.'', N''Candidates'', N''View candidates''),
    (17, N''Candidates.Manage'', N''Edit candidates, import the official roll number list and register candidates.'', N''Candidates'', N''Manage candidates''),
    (18, N''Academics.View'', N''See sessions, technologies and subjects.'', N''Academic setup'', N''View academic setup''),
    (19, N''Academics.Manage'', N''Add and edit sessions, technologies and subjects.'', N''Academic setup'', N''Manage academic setup''),
    (20, N''Papers.View'', N''Open question papers, including unreleased ones.'', N''Papers'', N''View papers''),
    (21, N''Papers.Manage'', N''Create papers, versions, parts and questions.'', N''Papers'', N''Draft papers''),
    (22, N''Papers.Approve'', N''Approve a paper version, which locks it.'', N''Papers'', N''Approve papers''),
    (23, N''AnswerKeys.View'', N''Read model answers.'', N''Answer keys'', N''View answer keys''),
    (24, N''AnswerKeys.Manage'', N''Write and revise answer keys.'', N''Answer keys'', N''Draft answer keys''),
    (25, N''AnswerKeys.Approve'', N''Approve an answer key, which locks it.'', N''Answer keys'', N''Approve answer keys''),
    (26, N''Rubrics.View'', N''Read marking rules.'', N''Marking rubrics'', N''View marking rubrics''),
    (27, N''Rubrics.Manage'', N''Write and revise marking rules.'', N''Marking rubrics'', N''Draft marking rubrics''),
    (28, N''Rubrics.Approve'', N''Approve a rubric for marking and AI evaluation.'', N''Marking rubrics'', N''Approve marking rubrics''),
    (29, N''Assignments.View'', N''See who marks which paper.'', N''Examiner assignment'', N''View examiner assignments''),
    (30, N''Assignments.Manage'', N''Assign examiners and allocate answer books.'', N''Examiner assignment'', N''Assign examiners''),
    (31, N''Assignments.ViewOwn'', N''See the papers assigned to oneself.'', N''Examiner assignment'', N''View own assignments'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] ON;
    EXEC(N'INSERT INTO [RolePermissions] ([PermissionId], [RoleId])
    VALUES (14, 1),
    (15, 1),
    (16, 1),
    (17, 1),
    (18, 1),
    (19, 1),
    (20, 1),
    (21, 1),
    (22, 1),
    (23, 1),
    (24, 1),
    (25, 1),
    (26, 1),
    (27, 1),
    (28, 1),
    (29, 1),
    (30, 1),
    (31, 1),
    (14, 2),
    (15, 2),
    (16, 2),
    (17, 2),
    (18, 2),
    (19, 2),
    (20, 2),
    (21, 2),
    (22, 2),
    (23, 2),
    (24, 2),
    (25, 2),
    (26, 2),
    (27, 2),
    (28, 2),
    (29, 2),
    (30, 2),
    (31, 4),
    (14, 5),
    (18, 5),
    (20, 5),
    (23, 5),
    (24, 5),
    (26, 5);
    INSERT INTO [RolePermissions] ([PermissionId], [RoleId])
    VALUES (27, 5),
    (29, 5)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_AcademicSessions_IsActive] ON [AcademicSessions] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AcademicSessions_Name] ON [AcademicSessions] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_AnswerBookAllocations_AssignmentId] ON [AnswerBookAllocations] ([AssignmentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_AnswerBookAllocations_PaperId] ON [AnswerBookAllocations] ([PaperId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AnswerBookAllocations_RegistrationSubjectId_PaperId] ON [AnswerBookAllocations] ([RegistrationSubjectId], [PaperId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AnswerKeyItems_AnswerKeyId_QuestionId] ON [AnswerKeyItems] ([AnswerKeyId], [QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_AnswerKeyItems_IsActive] ON [AnswerKeyItems] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_AnswerKeyItems_QuestionId] ON [AnswerKeyItems] ([QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_AnswerKeys_IsActive] ON [AnswerKeys] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_AnswerKey_Approved] ON [AnswerKeys] ([PaperVersionId]) WHERE [Status] = ''Approved''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_AnswerKey_Draft] ON [AnswerKeys] ([PaperVersionId]) WHERE [Status] = ''Draft''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [UX_AnswerKey_Number] ON [AnswerKeys] ([PaperVersionId], [VersionNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_Candidates_FullName] ON [Candidates] ([FullName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_Candidates_IsActive] ON [Candidates] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Candidates_RegistrationNumber] ON [Candidates] ([RegistrationNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_Candidates_TechnologyId] ON [Candidates] ([TechnologyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_Examinations_AcademicSessionId] ON [Examinations] ([AcademicSessionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Examinations_Code] ON [Examinations] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_Examinations_IsActive] ON [Examinations] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_Examinations_Status] ON [Examinations] ([Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ExaminationSubjects_ExaminationId_TechnologyId_SubjectId] ON [ExaminationSubjects] ([ExaminationId], [TechnologyId], [SubjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_ExaminationSubjects_SubjectId] ON [ExaminationSubjects] ([SubjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_ExaminationSubjects_TechnologyId] ON [ExaminationSubjects] ([TechnologyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ExaminerAssignments_ExaminerId_PaperVersionId] ON [ExaminerAssignments] ([ExaminerId], [PaperVersionId]) WHERE [Status] <> ''Cancelled''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_ExaminerAssignments_IsActive] ON [ExaminerAssignments] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_ExaminerAssignments_PaperVersionId] ON [ExaminerAssignments] ([PaperVersionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_ExamRegistrations_CandidateId] ON [ExamRegistrations] ([CandidateId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ExamRegistrations_ExaminationId_CandidateId] ON [ExamRegistrations] ([ExaminationId], [CandidateId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ExamRegistrations_ExaminationId_RollNumber] ON [ExamRegistrations] ([ExaminationId], [RollNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_ExamRegistrations_IsActive] ON [ExamRegistrations] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_ExamRegistrations_TechnologyId] ON [ExamRegistrations] ([TechnologyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_MarkingRubrics_IsActive] ON [MarkingRubrics] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_MarkingRubric_Approved] ON [MarkingRubrics] ([PaperVersionId]) WHERE [Status] = ''Approved''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_MarkingRubric_Draft] ON [MarkingRubrics] ([PaperVersionId]) WHERE [Status] = ''Draft''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [UX_MarkingRubric_Number] ON [MarkingRubrics] ([PaperVersionId], [VersionNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_OfficialRollNumbers_ExaminationId_RegistrationNumber] ON [OfficialRollNumbers] ([ExaminationId], [RegistrationNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_OfficialRollNumbers_ExaminationId_RollNumber] ON [OfficialRollNumbers] ([ExaminationId], [RollNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_OfficialRollNumbers_IsActive] ON [OfficialRollNumbers] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_OfficialRollNumbers_TechnologyId] ON [OfficialRollNumbers] ([TechnologyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_PaperParts_IsActive] ON [PaperParts] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_PaperParts_PaperVersionId] ON [PaperParts] ([PaperVersionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_Papers_ExamDate] ON [Papers] ([ExamDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Papers_ExaminationId_SubjectId_PaperType] ON [Papers] ([ExaminationId], [SubjectId], [PaperType]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_Papers_IsActive] ON [Papers] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_Papers_SubjectId] ON [Papers] ([SubjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_PaperVersions_IsActive] ON [PaperVersions] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_PaperVersion_Approved] ON [PaperVersions] ([PaperId]) WHERE [Status] = ''Approved''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_PaperVersion_Draft] ON [PaperVersions] ([PaperId]) WHERE [Status] = ''Draft''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [UX_PaperVersion_Number] ON [PaperVersions] ([PaperId], [VersionNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_Questions_IsActive] ON [Questions] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_Questions_ParentId] ON [Questions] ([ParentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_Questions_PartId] ON [Questions] ([PartId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_RegistrationSubjects_ExaminationSubjectId] ON [RegistrationSubjects] ([ExaminationSubjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_RegistrationSubjects_RegistrationId_ExaminationSubjectId] ON [RegistrationSubjects] ([RegistrationId], [ExaminationSubjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_RubricItems_IsActive] ON [RubricItems] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_RubricItems_QuestionId] ON [RubricItems] ([QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_RubricItems_RubricId_QuestionId] ON [RubricItems] ([RubricId], [QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_RubricPoints_RubricItemId] ON [RubricPoints] ([RubricItemId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Subjects_Code] ON [Subjects] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_Subjects_IsActive] ON [Subjects] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_Subjects_Name] ON [Subjects] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Technologies_Code] ON [Technologies] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_Technologies_IsActive] ON [Technologies] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Technologies_Name] ON [Technologies] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    CREATE INDEX [IX_TechnologySubjects_SubjectId] ON [TechnologySubjects] ([SubjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217154604_AcademicManagement'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217154604_AcademicManagement', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    DROP INDEX [UX_PaperVersion_Draft] ON [PaperVersions];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    DROP INDEX [UX_MarkingRubric_Draft] ON [MarkingRubrics];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    DROP INDEX [UX_AnswerKey_Draft] ON [AnswerKeys];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 2 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 4 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 5 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 6 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 7 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 9 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 10 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    ALTER TABLE [PaperVersions] ADD [SubmittedAt] datetime2(3) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    ALTER TABLE [PaperVersions] ADD [SubmittedBy] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    ALTER TABLE [MarkingRubrics] ADD [SubmittedAt] datetime2(3) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    ALTER TABLE [MarkingRubrics] ADD [SubmittedBy] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    ALTER TABLE [AnswerKeys] ADD [SubmittedAt] datetime2(3) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    ALTER TABLE [AnswerKeys] ADD [SubmittedBy] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    CREATE TABLE [DocumentEvents] (
        [Id] int NOT NULL IDENTITY,
        [PaperVersionId] int NULL,
        [AnswerKeyId] int NULL,
        [MarkingRubricId] int NULL,
        [Type] nvarchar(20) NOT NULL,
        [UserId] int NOT NULL,
        [OccurredAt] datetime2(3) NOT NULL,
        [Description] nvarchar(500) NOT NULL,
        [Comment] nvarchar(1000) NULL,
        CONSTRAINT [PK_DocumentEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_DocumentEvents_OneDocument] CHECK ((CASE WHEN [PaperVersionId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [AnswerKeyId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [MarkingRubricId] IS NULL THEN 0 ELSE 1 END) = 1),
        CONSTRAINT [FK_DocumentEvents_AnswerKeys_AnswerKeyId] FOREIGN KEY ([AnswerKeyId]) REFERENCES [AnswerKeys] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DocumentEvents_MarkingRubrics_MarkingRubricId] FOREIGN KEY ([MarkingRubricId]) REFERENCES [MarkingRubrics] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DocumentEvents_PaperVersions_PaperVersionId] FOREIGN KEY ([PaperVersionId]) REFERENCES [PaperVersions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DocumentEvents_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'UPDATE [Roles] SET [Description] = N''Manages users, roles and system configuration, with access to every module.''
    WHERE [Id] = 1;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'UPDATE [Roles] SET [Description] = N''Manages examinations, candidates, papers and examiner assignments.''
    WHERE [Id] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_PaperVersion_Draft] ON [PaperVersions] ([PaperId]) WHERE [Status] IN (''Draft'', ''Submitted'')');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'ALTER TABLE [PaperVersions] ADD CONSTRAINT [CK_PaperVersion_SeparateApproval] CHECK ([ApprovedBy] IS NULL OR [SubmittedBy] IS NULL OR [ApprovedBy] <> [SubmittedBy])');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_MarkingRubric_Draft] ON [MarkingRubrics] ([PaperVersionId]) WHERE [Status] IN (''Draft'', ''Submitted'')');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'ALTER TABLE [MarkingRubrics] ADD CONSTRAINT [CK_MarkingRubric_SeparateApproval] CHECK ([ApprovedBy] IS NULL OR [SubmittedBy] IS NULL OR [ApprovedBy] <> [SubmittedBy])');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_AnswerKey_Draft] ON [AnswerKeys] ([PaperVersionId]) WHERE [Status] IN (''Draft'', ''Submitted'')');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'ALTER TABLE [AnswerKeys] ADD CONSTRAINT [CK_AnswerKey_SeparateApproval] CHECK ([ApprovedBy] IS NULL OR [SubmittedBy] IS NULL OR [ApprovedBy] <> [SubmittedBy])');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    CREATE INDEX [IX_DocumentEvents_AnswerKeyId] ON [DocumentEvents] ([AnswerKeyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    CREATE INDEX [IX_DocumentEvents_MarkingRubricId] ON [DocumentEvents] ([MarkingRubricId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    CREATE INDEX [IX_DocumentEvents_PaperVersionId] ON [DocumentEvents] ([PaperVersionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    CREATE INDEX [IX_DocumentEvents_UserId] ON [DocumentEvents] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'INSERT INTO [DocumentEvents] ([PaperVersionId], [Type], [UserId], [OccurredAt], [Description])
    SELECT x.[Id], x.[Type], x.[UserId], x.[At], x.[Description] FROM (
        SELECT d.[Id], N''Created'' AS [Type], d.[CreatedBy] AS [UserId], d.[CreatedAt] AS [At], N''Created'' AS [Description], 1 AS [Step] FROM [PaperVersions] d
        UNION ALL
        SELECT d.[Id], N''Edited'', a.[ActorUserId], a.[OccurredAt], a.[Description], 2 FROM [PaperVersions] d
        JOIN [AuditLogs] a ON a.[EntityType] = N''PaperVersion'' AND a.[EntityId] = CONVERT(nvarchar(60), d.[Id]) AND a.[Action] IN (''Paper.VersionUpdated'', ''Paper.StructureChanged'')
        UNION ALL
        SELECT d.[Id], N''Approved'', d.[ApprovedBy], d.[ApprovedAt], N''Approved'', 3 FROM [PaperVersions] d
    ) x WHERE x.[UserId] IS NOT NULL AND x.[At] IS NOT NULL ORDER BY x.[At], x.[Step];
    INSERT INTO [DocumentEvents] ([AnswerKeyId], [Type], [UserId], [OccurredAt], [Description])
    SELECT x.[Id], x.[Type], x.[UserId], x.[At], x.[Description] FROM (
        SELECT d.[Id], N''Created'' AS [Type], d.[CreatedBy] AS [UserId], d.[CreatedAt] AS [At], N''Created'' AS [Description], 1 AS [Step] FROM [AnswerKeys] d
        UNION ALL
        SELECT d.[Id], N''Edited'', a.[ActorUserId], a.[OccurredAt], a.[Description], 2 FROM [AnswerKeys] d
        JOIN [AuditLogs] a ON a.[EntityType] = N''AnswerKey'' AND a.[EntityId] = CONVERT(nvarchar(60), d.[Id]) AND a.[Action] IN (''AnswerKey.Updated'')
        UNION ALL
        SELECT d.[Id], N''Approved'', d.[ApprovedBy], d.[ApprovedAt], N''Approved'', 3 FROM [AnswerKeys] d
    ) x WHERE x.[UserId] IS NOT NULL AND x.[At] IS NOT NULL ORDER BY x.[At], x.[Step];
    INSERT INTO [DocumentEvents] ([MarkingRubricId], [Type], [UserId], [OccurredAt], [Description])
    SELECT x.[Id], x.[Type], x.[UserId], x.[At], x.[Description] FROM (
        SELECT d.[Id], N''Created'' AS [Type], d.[CreatedBy] AS [UserId], d.[CreatedAt] AS [At], N''Created'' AS [Description], 1 AS [Step] FROM [MarkingRubrics] d
        UNION ALL
        SELECT d.[Id], N''Edited'', a.[ActorUserId], a.[OccurredAt], a.[Description], 2 FROM [MarkingRubrics] d
        JOIN [AuditLogs] a ON a.[EntityType] = N''MarkingRubric'' AND a.[EntityId] = CONVERT(nvarchar(60), d.[Id]) AND a.[Action] IN (''Rubric.Updated'')
        UNION ALL
        SELECT d.[Id], N''Approved'', d.[ApprovedBy], d.[ApprovedAt], N''Approved'', 3 FROM [MarkingRubrics] d
    ) x WHERE x.[UserId] IS NOT NULL AND x.[At] IS NOT NULL ORDER BY x.[At], x.[Step];');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_DocumentEvents_Immutable] ON [dbo].[DocumentEvents] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        THROW 51000, ''Approval history cannot be changed or deleted.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261217162611_SeparateApproval'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261217162611_SeparateApproval', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [Questions] DROP CONSTRAINT [CK_Questions_Marks];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [RubricPoints] ADD [AllowsPartial] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [RubricPoints] ADD [Evidence] nvarchar(1000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [RubricItems] ADD [ZeroMarkConditions] nvarchar(2000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [Questions] ADD [Confidence] decimal(4,3) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [Questions] ADD [ReviewReason] nvarchar(500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [Questions] ADD [SourcePage] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [PaperVersions] ADD [DurationMinutes] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [PaperVersions] ADD [SourceUploadId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [PaperVersions] ADD [StructureConfirmedAt] datetime2(3) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [PaperVersions] ADD [StructureConfirmedBy] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [OfficialRollNumbers] ADD [Centre] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [OfficialRollNumbers] ADD [SubjectCodes] nvarchar(max) NOT NULL DEFAULT N'[]';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [MarkingRubrics] ADD [Instructions] nvarchar(4000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [Examinations] ADD [Board] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [Examinations] ADD [Centres] nvarchar(max) NOT NULL DEFAULT N'[]';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [Examinations] ADD [Programme] nvarchar(150) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [AnswerKeyItems] ADD [PartialMarks] nvarchar(4000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    CREATE TABLE [PaperUploads] (
        [Id] int NOT NULL IDENTITY,
        [FileName] nvarchar(200) NOT NULL,
        [ContentType] nvarchar(50) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [PageCount] int NOT NULL,
        [Sha256] char(64) NOT NULL,
        [StorageKey] nvarchar(100) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [Error] nvarchar(500) NULL,
        [PaperId] int NULL,
        [VerifiedAt] datetime2(3) NULL,
        [VerifiedBy] int NULL,
        [FieldsUpdatedAt] datetime2(3) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PaperUploads] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PaperUploads_Verified] CHECK ([Status] <> 'Verified' OR ([VerifiedAt] IS NOT NULL AND [VerifiedBy] IS NOT NULL)),
        CONSTRAINT [FK_PaperUploads_Papers_PaperId] FOREIGN KEY ([PaperId]) REFERENCES [Papers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    CREATE TABLE [PaperExtractions] (
        [Id] int NOT NULL IDENTITY,
        [PaperUploadId] int NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [Engine] nvarchar(100) NULL,
        [Error] nvarchar(500) NULL,
        [RequestedAt] datetime2(3) NOT NULL,
        [RequestedBy] int NULL,
        [StartedAt] datetime2(3) NULL,
        [CompletedAt] datetime2(3) NULL,
        [MeanConfidence] decimal(4,3) NULL,
        [Text] nvarchar(max) NULL,
        CONSTRAINT [PK_PaperExtractions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PaperExtractions_PaperUploads_PaperUploadId] FOREIGN KEY ([PaperUploadId]) REFERENCES [PaperUploads] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    CREATE TABLE [PaperFieldChanges] (
        [Id] int NOT NULL IDENTITY,
        [PaperUploadId] int NOT NULL,
        [Field] nvarchar(20) NOT NULL,
        [Type] nvarchar(20) NOT NULL,
        [OldValue] nvarchar(4000) NULL,
        [NewValue] nvarchar(4000) NULL,
        [Confidence] decimal(4,3) NULL,
        [UserId] int NULL,
        [OccurredAt] datetime2(3) NOT NULL,
        CONSTRAINT [PK_PaperFieldChanges] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PaperFieldChanges_PaperUploads_PaperUploadId] FOREIGN KEY ([PaperUploadId]) REFERENCES [PaperUploads] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PaperFieldChanges_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    CREATE TABLE [PaperUploadFields] (
        [Id] int NOT NULL IDENTITY,
        [PaperUploadId] int NOT NULL,
        [Field] nvarchar(20) NOT NULL,
        [Value] nvarchar(4000) NULL,
        [ExtractedValue] nvarchar(4000) NULL,
        [Confidence] decimal(4,3) NULL,
        [Page] int NULL,
        [Evidence] nvarchar(500) NULL,
        [IsConfirmed] bit NOT NULL,
        CONSTRAINT [PK_PaperUploadFields] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PaperUploadFields_PaperUploads_PaperUploadId] FOREIGN KEY ([PaperUploadId]) REFERENCES [PaperUploads] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] ON;
    EXEC(N'INSERT INTO [RolePermissions] ([PermissionId], [RoleId])
    VALUES (28, 5)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    EXEC(N'UPDATE [Roles] SET [Description] = N''Approves marking rubrics, and reviews and moderates examiner marks.''
    WHERE [Id] = 5;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    EXEC(N'ALTER TABLE [Questions] ADD CONSTRAINT [CK_Questions_Marks] CHECK ([MaximumMarks] >= 0)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    CREATE INDEX [IX_PaperVersions_SourceUploadId] ON [PaperVersions] ([SourceUploadId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    EXEC(N'UPDATE v SET v.[DurationMinutes] = p.[DurationMinutes] FROM [PaperVersions] v JOIN [Papers] p ON p.[Id] = v.[PaperId] WHERE v.[DurationMinutes] = 0;
    UPDATE [PaperVersions] SET [StructureConfirmedAt] = [ApprovedAt], [StructureConfirmedBy] = [ApprovedBy] WHERE [Status] IN (N''Approved'', N''Superseded'') AND [StructureConfirmedAt] IS NULL;
    UPDATE [Examinations] SET [Board] = N''PBTE Lahore'' WHERE [Board] IS NULL;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_PaperFieldChanges_Immutable] ON [dbo].[PaperFieldChanges] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        THROW 51000, ''The history of extracted values cannot be changed or deleted.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    EXEC(N'ALTER TABLE [PaperVersions] ADD CONSTRAINT [CK_PaperVersions_Duration] CHECK ([DurationMinutes] > 0)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    CREATE INDEX [IX_PaperExtractions_PaperUploadId] ON [PaperExtractions] ([PaperUploadId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    CREATE INDEX [IX_PaperExtractions_Status] ON [PaperExtractions] ([Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    CREATE INDEX [IX_PaperFieldChanges_PaperUploadId] ON [PaperFieldChanges] ([PaperUploadId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    CREATE INDEX [IX_PaperFieldChanges_UserId] ON [PaperFieldChanges] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PaperUploadFields_PaperUploadId_Field] ON [PaperUploadFields] ([PaperUploadId], [Field]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    CREATE INDEX [IX_PaperUploads_IsActive] ON [PaperUploads] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    CREATE INDEX [IX_PaperUploads_PaperId] ON [PaperUploads] ([PaperId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    CREATE INDEX [IX_PaperUploads_Sha256] ON [PaperUploads] ([Sha256]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    CREATE INDEX [IX_PaperUploads_Status] ON [PaperUploads] ([Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    ALTER TABLE [PaperVersions] ADD CONSTRAINT [FK_PaperVersions_PaperUploads_SourceUploadId] FOREIGN KEY ([SourceUploadId]) REFERENCES [PaperUploads] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218115631_ExaminationPaperScanning'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261218115631_ExaminationPaperScanning', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE TABLE [BarcodeInventory] (
        [Id] int NOT NULL IDENTITY,
        [ExaminationId] int NOT NULL,
        [Serial] nvarchar(40) NOT NULL,
        [Centre] nvarchar(100) NULL,
        [Status] nvarchar(20) NOT NULL,
        [VoidReason] nvarchar(500) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_BarcodeInventory] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_BarcodeInventory_Voided] CHECK ([Status] <> 'Voided' OR [VoidReason] IS NOT NULL),
        CONSTRAINT [FK_BarcodeInventory_Examinations_ExaminationId] FOREIGN KEY ([ExaminationId]) REFERENCES [Examinations] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE TABLE [ScanningBatches] (
        [Id] int NOT NULL IDENTITY,
        [BatchNumber] nvarchar(30) NOT NULL,
        [ExaminationId] int NOT NULL,
        [PaperId] int NOT NULL,
        [TechnologyId] int NULL,
        [Centre] nvarchar(100) NULL,
        [ScanDate] date NOT NULL,
        [OperatorId] int NOT NULL,
        [Description] nvarchar(500) NULL,
        [Status] nvarchar(20) NOT NULL,
        [OpenedAt] datetime2(3) NULL,
        [ClosedAt] datetime2(3) NULL,
        [ClosedBy] int NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ScanningBatches] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ScanningBatches_Closed] CHECK ([Status] <> 'Closed' OR [ClosedAt] IS NOT NULL),
        CONSTRAINT [FK_ScanningBatches_Examinations_ExaminationId] FOREIGN KEY ([ExaminationId]) REFERENCES [Examinations] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ScanningBatches_Papers_PaperId] FOREIGN KEY ([PaperId]) REFERENCES [Papers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ScanningBatches_Technologies_TechnologyId] FOREIGN KEY ([TechnologyId]) REFERENCES [Technologies] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ScanningBatches_Users_ClosedBy] FOREIGN KEY ([ClosedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ScanningBatches_Users_OperatorId] FOREIGN KEY ([OperatorId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE TABLE [AnswerBooks] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(30) NOT NULL,
        [BatchId] int NOT NULL,
        [ExaminationId] int NOT NULL,
        [PaperId] int NOT NULL,
        [Status] nvarchar(40) NOT NULL,
        [StatusReason] nvarchar(500) NULL,
        [BarcodeSerial] nvarchar(40) NULL,
        [BarcodeInventoryId] int NULL,
        [BarcodeValidation] nvarchar(30) NULL,
        [RollNumber] nvarchar(20) NULL,
        [RegistrationId] int NULL,
        [CandidateId] int NULL,
        [RegistrationSubjectId] int NULL,
        [PaperVersionId] int NULL,
        [PageCount] int NOT NULL,
        [WrittenPages] int NOT NULL,
        [BlankPages] int NOT NULL,
        [UnaccountedPages] int NOT NULL,
        [InventoryStatus] nvarchar(30) NOT NULL,
        [InventoryNote] nvarchar(500) NULL,
        [ProcessedAt] datetime2(3) NULL,
        [VerifiedAt] datetime2(3) NULL,
        [ApprovedAt] datetime2(3) NULL,
        [ApprovedBy] int NULL,
        [ReadyAt] datetime2(3) NULL,
        [RejectedAt] datetime2(3) NULL,
        [RejectedBy] int NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_AnswerBooks] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AnswerBooks_Approved] CHECK ([Status] NOT IN ('Approved', 'ReadyForEvaluation') OR ([ApprovedAt] IS NOT NULL AND [ApprovedBy] IS NOT NULL AND [BarcodeInventoryId] IS NOT NULL AND [RegistrationSubjectId] IS NOT NULL AND [PaperVersionId] IS NOT NULL)),
        CONSTRAINT [CK_AnswerBooks_Pages] CHECK ([PageCount] >= 0 AND [WrittenPages] >= 0 AND [BlankPages] >= 0 AND [UnaccountedPages] >= 0 AND [WrittenPages] + [BlankPages] + [UnaccountedPages] = [PageCount]),
        CONSTRAINT [CK_AnswerBooks_Rejected] CHECK ([Status] <> 'Rejected' OR ([RejectedAt] IS NOT NULL AND [RejectedBy] IS NOT NULL)),
        CONSTRAINT [CK_AnswerBooks_SeparateApproval] CHECK ([ApprovedBy] IS NULL OR [CreatedBy] IS NULL OR [ApprovedBy] <> [CreatedBy]),
        CONSTRAINT [FK_AnswerBooks_BarcodeInventory_BarcodeInventoryId] FOREIGN KEY ([BarcodeInventoryId]) REFERENCES [BarcodeInventory] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerBooks_Candidates_CandidateId] FOREIGN KEY ([CandidateId]) REFERENCES [Candidates] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerBooks_ExamRegistrations_RegistrationId] FOREIGN KEY ([RegistrationId]) REFERENCES [ExamRegistrations] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerBooks_Examinations_ExaminationId] FOREIGN KEY ([ExaminationId]) REFERENCES [Examinations] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerBooks_PaperVersions_PaperVersionId] FOREIGN KEY ([PaperVersionId]) REFERENCES [PaperVersions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerBooks_Papers_PaperId] FOREIGN KEY ([PaperId]) REFERENCES [Papers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerBooks_RegistrationSubjects_RegistrationSubjectId] FOREIGN KEY ([RegistrationSubjectId]) REFERENCES [RegistrationSubjects] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerBooks_ScanningBatches_BatchId] FOREIGN KEY ([BatchId]) REFERENCES [ScanningBatches] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerBooks_Users_ApprovedBy] FOREIGN KEY ([ApprovedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerBooks_Users_RejectedBy] FOREIGN KEY ([RejectedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE TABLE [AnswerBookBarcodes] (
        [Id] int NOT NULL IDENTITY,
        [AnswerBookId] int NOT NULL,
        [Serial] nvarchar(40) NULL,
        [Source] nvarchar(20) NOT NULL,
        [Confidence] decimal(4,3) NULL,
        [Format] nvarchar(30) NULL,
        [PageSequence] int NULL,
        [ImageKey] nvarchar(100) NULL,
        [Evidence] nvarchar(500) NULL,
        [Validation] nvarchar(30) NOT NULL,
        [Reason] nvarchar(500) NULL,
        [UserId] int NULL,
        [RecordedAt] datetime2(3) NOT NULL,
        CONSTRAINT [PK_AnswerBookBarcodes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AnswerBookBarcodes_AnswerBooks_AnswerBookId] FOREIGN KEY ([AnswerBookId]) REFERENCES [AnswerBooks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerBookBarcodes_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE TABLE [BookletApprovalRecords] (
        [Id] int NOT NULL IDENTITY,
        [AnswerBookId] int NOT NULL,
        [Decision] nvarchar(20) NOT NULL,
        [Comment] nvarchar(1000) NULL,
        [Checklist] nvarchar(4000) NOT NULL,
        [DecidedBy] int NOT NULL,
        [DecidedAt] datetime2(3) NOT NULL,
        CONSTRAINT [PK_BookletApprovalRecords] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_BookletApprovalRecords_Comment] CHECK ([Decision] = 'Approved' OR [Comment] IS NOT NULL),
        CONSTRAINT [FK_BookletApprovalRecords_AnswerBooks_AnswerBookId] FOREIGN KEY ([AnswerBookId]) REFERENCES [AnswerBooks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BookletApprovalRecords_Users_DecidedBy] FOREIGN KEY ([DecidedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE TABLE [BookletVerificationRecords] (
        [Id] int NOT NULL IDENTITY,
        [AnswerBookId] int NOT NULL,
        [BarcodeIntegrity] nvarchar(20) NOT NULL,
        [CandidateMatch] nvarchar(20) NOT NULL,
        [ExaminationMatch] nvarchar(20) NOT NULL,
        [SubjectMatch] nvarchar(20) NOT NULL,
        [PaperMatch] nvarchar(20) NOT NULL,
        [CoverDataQuality] nvarchar(20) NOT NULL,
        [Outcome] nvarchar(20) NOT NULL,
        [Findings] nvarchar(max) NOT NULL,
        [RequestedBy] int NULL,
        [VerifiedAt] datetime2(3) NOT NULL,
        CONSTRAINT [PK_BookletVerificationRecords] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_BookletVerificationRecords_AnswerBooks_AnswerBookId] FOREIGN KEY ([AnswerBookId]) REFERENCES [AnswerBooks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BookletVerificationRecords_Users_RequestedBy] FOREIGN KEY ([RequestedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE TABLE [CoverExtractions] (
        [Id] int NOT NULL IDENTITY,
        [AnswerBookId] int NOT NULL,
        [Engine] nvarchar(100) NOT NULL,
        [CoverPageSequence] int NULL,
        [MeanConfidence] decimal(4,3) NULL,
        [ExtractedAt] datetime2(3) NOT NULL,
        CONSTRAINT [PK_CoverExtractions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CoverExtractions_AnswerBooks_AnswerBookId] FOREIGN KEY ([AnswerBookId]) REFERENCES [AnswerBooks] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE TABLE [CoverFieldCorrections] (
        [Id] int NOT NULL IDENTITY,
        [AnswerBookId] int NOT NULL,
        [Field] nvarchar(30) NOT NULL,
        [Type] nvarchar(20) NOT NULL,
        [OldValue] nvarchar(300) NULL,
        [NewValue] nvarchar(300) NULL,
        [OriginalConfidence] decimal(4,3) NULL,
        [Reason] nvarchar(500) NULL,
        [UserId] int NULL,
        [OccurredAt] datetime2(3) NOT NULL,
        CONSTRAINT [PK_CoverFieldCorrections] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CoverFieldCorrections_Reason] CHECK ([Type] <> 'Corrected' OR [UserId] IS NULL OR [Reason] IS NOT NULL),
        CONSTRAINT [FK_CoverFieldCorrections_AnswerBooks_AnswerBookId] FOREIGN KEY ([AnswerBookId]) REFERENCES [AnswerBooks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CoverFieldCorrections_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE TABLE [CoverFields] (
        [Id] int NOT NULL IDENTITY,
        [AnswerBookId] int NOT NULL,
        [Field] nvarchar(30) NOT NULL,
        [Value] nvarchar(300) NULL,
        [ExtractedValue] nvarchar(300) NULL,
        [Confidence] decimal(4,3) NULL,
        [Evidence] nvarchar(500) NULL,
        [ImageKey] nvarchar(100) NULL,
        [IsConfirmed] bit NOT NULL,
        [ConfirmedBy] int NULL,
        [ConfirmedAt] datetime2(3) NULL,
        CONSTRAINT [PK_CoverFields] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CoverFields_AnswerBooks_AnswerBookId] FOREIGN KEY ([AnswerBookId]) REFERENCES [AnswerBooks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CoverFields_Users_ConfirmedBy] FOREIGN KEY ([ConfirmedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE TABLE [ProcessingJobs] (
        [Id] int NOT NULL IDENTITY,
        [AnswerBookId] int NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [Attempts] int NOT NULL,
        [Engine] nvarchar(100) NULL,
        [Error] nvarchar(500) NULL,
        [RequestedAt] datetime2(3) NOT NULL,
        [RequestedBy] int NULL,
        [StartedAt] datetime2(3) NULL,
        [CompletedAt] datetime2(3) NULL,
        CONSTRAINT [PK_ProcessingJobs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProcessingJobs_AnswerBooks_AnswerBookId] FOREIGN KEY ([AnswerBookId]) REFERENCES [AnswerBooks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ProcessingJobs_Users_RequestedBy] FOREIGN KEY ([RequestedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE TABLE [ScannedFiles] (
        [Id] int NOT NULL IDENTITY,
        [BatchId] int NOT NULL,
        [AnswerBookId] int NULL,
        [Position] int NOT NULL,
        [FileName] nvarchar(200) NOT NULL,
        [ContentType] nvarchar(50) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [PageCount] int NOT NULL,
        [Sha256] char(64) NOT NULL,
        [StorageKey] nvarchar(100) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [Error] nvarchar(500) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ScannedFiles] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ScannedFiles_AnswerBooks_AnswerBookId] FOREIGN KEY ([AnswerBookId]) REFERENCES [AnswerBooks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ScannedFiles_ScanningBatches_BatchId] FOREIGN KEY ([BatchId]) REFERENCES [ScanningBatches] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE TABLE [AnswerBookPages] (
        [Id] int NOT NULL IDENTITY,
        [AnswerBookId] int NOT NULL,
        [ScannedFileId] int NOT NULL,
        [FilePage] int NOT NULL,
        [ScanSequence] int NOT NULL,
        [DocumentPageNumber] int NULL,
        [IsCover] bit NOT NULL,
        [Classification] nvarchar(30) NOT NULL,
        [DetectedContent] nvarchar(20) NOT NULL,
        [Confidence] decimal(4,3) NOT NULL,
        [InkCoverage] decimal(5,4) NOT NULL,
        [Sharpness] decimal(9,1) NOT NULL,
        [Contrast] decimal(5,1) NOT NULL,
        [Readability] nvarchar(20) NOT NULL,
        [RotationDegrees] int NOT NULL,
        [IsDamaged] bit NOT NULL,
        [DuplicateOfPageId] int NULL,
        [Fingerprint] varchar(64) NOT NULL,
        [ThumbnailKey] nvarchar(100) NULL,
        [Note] nvarchar(500) NULL,
        [IsReviewed] bit NOT NULL,
        [ReviewedBy] int NULL,
        [ReviewedAt] datetime2(3) NULL,
        CONSTRAINT [PK_AnswerBookPages] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AnswerBookPages_Rotation] CHECK ([RotationDegrees] IN (0, 90, 180, 270)),
        CONSTRAINT [CK_AnswerBookPages_Sequence] CHECK ([ScanSequence] > 0 AND [FilePage] > 0),
        CONSTRAINT [FK_AnswerBookPages_AnswerBookPages_DuplicateOfPageId] FOREIGN KEY ([DuplicateOfPageId]) REFERENCES [AnswerBookPages] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerBookPages_AnswerBooks_AnswerBookId] FOREIGN KEY ([AnswerBookId]) REFERENCES [AnswerBooks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerBookPages_ScannedFiles_ScannedFileId] FOREIGN KEY ([ScannedFileId]) REFERENCES [ScannedFiles] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerBookPages_Users_ReviewedBy] FOREIGN KEY ([ReviewedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE TABLE [PageAnomalies] (
        [Id] int NOT NULL IDENTITY,
        [AnswerBookId] int NOT NULL,
        [PageId] int NULL,
        [Type] nvarchar(30) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [Description] nvarchar(500) NOT NULL,
        [DetectedAt] datetime2(3) NOT NULL,
        [ResolvedAt] datetime2(3) NULL,
        [ResolvedBy] int NULL,
        [Resolution] nvarchar(500) NULL,
        CONSTRAINT [PK_PageAnomalies] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PageAnomalies_Resolved] CHECK ([Status] <> 'Resolved' OR [ResolvedAt] IS NOT NULL),
        CONSTRAINT [FK_PageAnomalies_AnswerBookPages_PageId] FOREIGN KEY ([PageId]) REFERENCES [AnswerBookPages] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PageAnomalies_AnswerBooks_AnswerBookId] FOREIGN KEY ([AnswerBookId]) REFERENCES [AnswerBooks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PageAnomalies_Users_ResolvedBy] FOREIGN KEY ([ResolvedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE TABLE [PageClassifications] (
        [Id] int NOT NULL IDENTITY,
        [PageId] int NOT NULL,
        [AnswerBookId] int NOT NULL,
        [OldClassification] nvarchar(30) NULL,
        [NewClassification] nvarchar(30) NOT NULL,
        [Source] nvarchar(20) NOT NULL,
        [Confidence] decimal(4,3) NULL,
        [Reason] nvarchar(500) NULL,
        [UserId] int NULL,
        [OccurredAt] datetime2(3) NOT NULL,
        CONSTRAINT [PK_PageClassifications] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PageClassifications_Reason] CHECK ([Source] <> 'Person' OR ([UserId] IS NOT NULL AND [Reason] IS NOT NULL)),
        CONSTRAINT [FK_PageClassifications_AnswerBookPages_PageId] FOREIGN KEY ([PageId]) REFERENCES [AnswerBookPages] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PageClassifications_AnswerBooks_AnswerBookId] FOREIGN KEY ([AnswerBookId]) REFERENCES [AnswerBooks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PageClassifications_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE TABLE [BookletExceptions] (
        [Id] int NOT NULL IDENTITY,
        [AnswerBookId] int NOT NULL,
        [Type] nvarchar(40) NOT NULL,
        [Severity] nvarchar(20) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [Field] nvarchar(30) NULL,
        [PageId] int NULL,
        [AnomalyId] int NULL,
        [Description] nvarchar(500) NOT NULL,
        [Expected] nvarchar(300) NULL,
        [Found] nvarchar(300) NULL,
        [RaisedAt] datetime2(3) NOT NULL,
        [ResolvedAt] datetime2(3) NULL,
        [ResolvedBy] int NULL,
        [Resolution] nvarchar(20) NULL,
        [ResolutionNote] nvarchar(500) NULL,
        CONSTRAINT [PK_BookletExceptions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_BookletExceptions_Reason] CHECK ([Resolution] IS NULL OR [Resolution] = 'Corrected' OR ([ResolvedBy] IS NOT NULL AND [ResolutionNote] IS NOT NULL)),
        CONSTRAINT [CK_BookletExceptions_Resolved] CHECK ([Status] <> 'Resolved' OR ([ResolvedAt] IS NOT NULL AND [Resolution] IS NOT NULL)),
        CONSTRAINT [FK_BookletExceptions_AnswerBookPages_PageId] FOREIGN KEY ([PageId]) REFERENCES [AnswerBookPages] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BookletExceptions_AnswerBooks_AnswerBookId] FOREIGN KEY ([AnswerBookId]) REFERENCES [AnswerBooks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BookletExceptions_PageAnomalies_AnomalyId] FOREIGN KEY ([AnomalyId]) REFERENCES [PageAnomalies] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_BookletExceptions_Users_ResolvedBy] FOREIGN KEY ([ResolvedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] ON;
    EXEC(N'INSERT INTO [Permissions] ([Id], [Code], [Description], [Module], [Name])
    VALUES (32, N''Scanning.View'', N''See scanning batches, answer books, their pages and exceptions.'', N''Answer book scanning'', N''View scanning''),
    (33, N''Scanning.Manage'', N''Create batches, upload scans, correct cover details, enter barcodes and classify pages.'', N''Answer book scanning'', N''Scan answer books''),
    (34, N''AnswerBooks.ResolveExceptions'', N''Settle warnings on answer books, such as unclear pages or low-confidence values.'', N''Answer book scanning'', N''Resolve exceptions''),
    (35, N''AnswerBooks.ResolveCritical'', N''Settle candidate, examination, subject, paper and barcode mismatches.'', N''Answer book scanning'', N''Resolve critical exceptions''),
    (36, N''AnswerBooks.Approve'', N''Approve or reject verified answer books for evaluation. Never one you worked on.'', N''Answer book scanning'', N''Approve answer books''),
    (37, N''BarcodeInventory.Manage'', N''Import and void the answer-book serial numbers issued for an examination.'', N''Answer book scanning'', N''Manage barcode inventory'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    EXEC(N'UPDATE [Roles] SET [Description] = N''Manages examinations, candidates, papers and examiner assignments, and approves scanned answer books.''
    WHERE [Id] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    EXEC(N'UPDATE [Roles] SET [Description] = N''Scans answer books, checks what was read and settles warnings.''
    WHERE [Id] = 3;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] ON;
    EXEC(N'INSERT INTO [RolePermissions] ([PermissionId], [RoleId])
    VALUES (32, 1),
    (33, 1),
    (34, 1),
    (35, 1),
    (36, 1),
    (37, 1),
    (32, 2),
    (34, 2),
    (35, 2),
    (36, 2),
    (37, 2),
    (32, 3),
    (33, 3),
    (34, 3)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBookBarcodes_AnswerBookId] ON [AnswerBookBarcodes] ([AnswerBookId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBookBarcodes_Serial] ON [AnswerBookBarcodes] ([Serial]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBookBarcodes_UserId] ON [AnswerBookBarcodes] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AnswerBookPages_AnswerBookId_ScanSequence] ON [AnswerBookPages] ([AnswerBookId], [ScanSequence]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBookPages_Classification] ON [AnswerBookPages] ([Classification]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBookPages_DuplicateOfPageId] ON [AnswerBookPages] ([DuplicateOfPageId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBookPages_ReviewedBy] ON [AnswerBookPages] ([ReviewedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBookPages_ScannedFileId] ON [AnswerBookPages] ([ScannedFileId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBooks_ApprovedBy] ON [AnswerBooks] ([ApprovedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_AnswerBooks_BarcodeInventoryId] ON [AnswerBooks] ([BarcodeInventoryId]) WHERE [BarcodeInventoryId] IS NOT NULL AND [Status] <> ''Rejected''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBooks_BatchId_Status] ON [AnswerBooks] ([BatchId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBooks_CandidateId] ON [AnswerBooks] ([CandidateId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AnswerBooks_Code] ON [AnswerBooks] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBooks_ExaminationId_Status] ON [AnswerBooks] ([ExaminationId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBooks_IsActive] ON [AnswerBooks] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBooks_PaperId] ON [AnswerBooks] ([PaperId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBooks_PaperVersionId] ON [AnswerBooks] ([PaperVersionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBooks_RegistrationId] ON [AnswerBooks] ([RegistrationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_AnswerBooks_RegistrationSubjectId] ON [AnswerBooks] ([RegistrationSubjectId]) WHERE [RegistrationSubjectId] IS NOT NULL AND [Status] <> ''Rejected''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBooks_RejectedBy] ON [AnswerBooks] ([RejectedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_AnswerBooks_RollNumber] ON [AnswerBooks] ([RollNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_BarcodeInventory_ExaminationId_Status] ON [BarcodeInventory] ([ExaminationId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_BarcodeInventory_IsActive] ON [BarcodeInventory] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE UNIQUE INDEX [IX_BarcodeInventory_Serial] ON [BarcodeInventory] ([Serial]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_BookletApprovalRecords_AnswerBookId] ON [BookletApprovalRecords] ([AnswerBookId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_BookletApprovalRecords_DecidedBy] ON [BookletApprovalRecords] ([DecidedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_BookletExceptions_AnomalyId] ON [BookletExceptions] ([AnomalyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_BookletExceptions_AnswerBookId_Status] ON [BookletExceptions] ([AnswerBookId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_BookletExceptions_PageId] ON [BookletExceptions] ([PageId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_BookletExceptions_ResolvedBy] ON [BookletExceptions] ([ResolvedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_BookletExceptions_Status_Severity_Type] ON [BookletExceptions] ([Status], [Severity], [Type]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_BookletVerificationRecords_AnswerBookId_Id] ON [BookletVerificationRecords] ([AnswerBookId], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_BookletVerificationRecords_RequestedBy] ON [BookletVerificationRecords] ([RequestedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_CoverExtractions_AnswerBookId] ON [CoverExtractions] ([AnswerBookId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_CoverFieldCorrections_AnswerBookId_Field] ON [CoverFieldCorrections] ([AnswerBookId], [Field]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_CoverFieldCorrections_UserId] ON [CoverFieldCorrections] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CoverFields_AnswerBookId_Field] ON [CoverFields] ([AnswerBookId], [Field]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_CoverFields_ConfirmedBy] ON [CoverFields] ([ConfirmedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_PageAnomalies_AnswerBookId_Status] ON [PageAnomalies] ([AnswerBookId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_PageAnomalies_PageId] ON [PageAnomalies] ([PageId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_PageAnomalies_ResolvedBy] ON [PageAnomalies] ([ResolvedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_PageClassifications_AnswerBookId] ON [PageClassifications] ([AnswerBookId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_PageClassifications_PageId] ON [PageClassifications] ([PageId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_PageClassifications_UserId] ON [PageClassifications] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_ProcessingJobs_AnswerBookId] ON [ProcessingJobs] ([AnswerBookId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_ProcessingJobs_RequestedBy] ON [ProcessingJobs] ([RequestedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_ProcessingJobs_Status] ON [ProcessingJobs] ([Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_ScannedFiles_AnswerBookId] ON [ScannedFiles] ([AnswerBookId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_ScannedFiles_BatchId_Status] ON [ScannedFiles] ([BatchId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_ScannedFiles_IsActive] ON [ScannedFiles] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ScannedFiles_Sha256] ON [ScannedFiles] ([Sha256]) WHERE [Status] <> ''Removed''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ScanningBatches_BatchNumber] ON [ScanningBatches] ([BatchNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_ScanningBatches_ClosedBy] ON [ScanningBatches] ([ClosedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_ScanningBatches_ExaminationId_Status] ON [ScanningBatches] ([ExaminationId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_ScanningBatches_IsActive] ON [ScanningBatches] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_ScanningBatches_OperatorId] ON [ScanningBatches] ([OperatorId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_ScanningBatches_PaperId] ON [ScanningBatches] ([PaperId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    CREATE INDEX [IX_ScanningBatches_TechnologyId] ON [ScanningBatches] ([TechnologyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_AnswerBookBarcodes_Immutable] ON [dbo].[AnswerBookBarcodes] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        THROW 51000, ''The barcode history of an answer book cannot be changed or deleted.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_CoverFieldCorrections_Immutable] ON [dbo].[CoverFieldCorrections] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        THROW 51000, ''The history of cover values cannot be changed or deleted.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_PageClassifications_Immutable] ON [dbo].[PageClassifications] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        THROW 51000, ''The history of page classifications cannot be changed or deleted.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_BookletApprovalRecords_Immutable] ON [dbo].[BookletApprovalRecords] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        THROW 51000, ''Approval decisions cannot be changed or deleted.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218144323_AnswerBookScanning'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261218144323_AnswerBookScanning', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    ALTER TABLE [AnswerBookPages] ADD [BarcodePageNumber] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    ALTER TABLE [AnswerBookPages] ADD [BarcodeStatus] nvarchar(20) NOT NULL DEFAULT N'NotChecked';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    ALTER TABLE [AnswerBookPages] ADD [BarcodeValue] nvarchar(60) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE TABLE [EvaluationRuns] (
        [Id] int NOT NULL IDENTITY,
        [AnswerBookId] int NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [Attempts] int NOT NULL,
        [PaperVersionId] int NOT NULL,
        [AnswerKeyId] int NULL,
        [RubricId] int NULL,
        [Engine] nvarchar(100) NULL,
        [Error] nvarchar(500) NULL,
        [InputTokens] bigint NOT NULL,
        [OutputTokens] bigint NOT NULL,
        [PagesSent] nvarchar(500) NOT NULL,
        [PagesWithheld] nvarchar(500) NOT NULL,
        [Unmatched] nvarchar(max) NULL,
        [RequestedBy] int NULL,
        [RequestedAt] datetime2(3) NOT NULL,
        [StartedAt] datetime2(3) NULL,
        [CompletedAt] datetime2(3) NULL,
        CONSTRAINT [PK_EvaluationRuns] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_EvaluationRuns_Completed] CHECK ([Status] <> 'Completed' OR ([CompletedAt] IS NOT NULL AND [AnswerKeyId] IS NOT NULL AND [RubricId] IS NOT NULL AND [Engine] IS NOT NULL)),
        CONSTRAINT [FK_EvaluationRuns_AnswerBooks_AnswerBookId] FOREIGN KEY ([AnswerBookId]) REFERENCES [AnswerBooks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_EvaluationRuns_AnswerKeys_AnswerKeyId] FOREIGN KEY ([AnswerKeyId]) REFERENCES [AnswerKeys] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_EvaluationRuns_MarkingRubrics_RubricId] FOREIGN KEY ([RubricId]) REFERENCES [MarkingRubrics] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_EvaluationRuns_PaperVersions_PaperVersionId] FOREIGN KEY ([PaperVersionId]) REFERENCES [PaperVersions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_EvaluationRuns_Users_RequestedBy] FOREIGN KEY ([RequestedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE TABLE [MarkSheets] (
        [Id] int NOT NULL IDENTITY,
        [AnswerBookId] int NOT NULL,
        [ExaminerId] int NOT NULL,
        [PaperVersionId] int NOT NULL,
        [RubricId] int NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [TotalMarks] decimal(6,2) NULL,
        [MaximumMarks] decimal(6,2) NOT NULL,
        [Comment] nvarchar(1000) NULL,
        [SubmittedAt] datetime2(3) NULL,
        [MarksUpdatedAt] datetime2(3) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_MarkSheets] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_MarkSheets_Submitted] CHECK ([Status] <> 'Submitted' OR ([SubmittedAt] IS NOT NULL AND [TotalMarks] IS NOT NULL AND [TotalMarks] >= 0 AND [TotalMarks] <= [MaximumMarks])),
        CONSTRAINT [FK_MarkSheets_AnswerBooks_AnswerBookId] FOREIGN KEY ([AnswerBookId]) REFERENCES [AnswerBooks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MarkSheets_MarkingRubrics_RubricId] FOREIGN KEY ([RubricId]) REFERENCES [MarkingRubrics] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MarkSheets_PaperVersions_PaperVersionId] FOREIGN KEY ([PaperVersionId]) REFERENCES [PaperVersions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MarkSheets_Users_ExaminerId] FOREIGN KEY ([ExaminerId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE TABLE [MarkRecommendations] (
        [Id] int NOT NULL IDENTITY,
        [RunId] int NOT NULL,
        [QuestionId] int NOT NULL,
        [IsAnswered] bit NOT NULL,
        [Pages] nvarchar(500) NOT NULL,
        [Transcript] nvarchar(max) NULL,
        [RecommendedMarks] decimal(6,2) NOT NULL,
        [MaximumMarks] decimal(6,2) NOT NULL,
        [ReadingConfidence] decimal(4,3) NOT NULL,
        [MappingConfidence] decimal(4,3) NOT NULL,
        [MarkingConfidence] decimal(4,3) NOT NULL,
        [Criteria] nvarchar(max) NOT NULL,
        [Reasoning] nvarchar(max) NULL,
        [Feedback] nvarchar(max) NULL,
        [NeedsReview] bit NOT NULL,
        [ReviewReason] nvarchar(1000) NULL,
        CONSTRAINT [PK_MarkRecommendations] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_MarkRecommendations_Marks] CHECK ([RecommendedMarks] >= 0 AND [RecommendedMarks] <= [MaximumMarks]),
        CONSTRAINT [CK_MarkRecommendations_Unanswered] CHECK ([IsAnswered] = 1 OR [RecommendedMarks] = 0),
        CONSTRAINT [FK_MarkRecommendations_EvaluationRuns_RunId] FOREIGN KEY ([RunId]) REFERENCES [EvaluationRuns] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_MarkRecommendations_Questions_QuestionId] FOREIGN KEY ([QuestionId]) REFERENCES [Questions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE TABLE [ExaminerMarks] (
        [Id] int NOT NULL IDENTITY,
        [MarkSheetId] int NOT NULL,
        [QuestionId] int NOT NULL,
        [RecommendationId] int NULL,
        [Marks] decimal(6,2) NOT NULL,
        [Reason] nvarchar(1000) NULL,
        [Feedback] nvarchar(2000) NULL,
        [Counts] bit NULL,
        [MarkedAt] datetime2(3) NOT NULL,
        CONSTRAINT [PK_ExaminerMarks] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ExaminerMarks_Marks] CHECK ([Marks] >= 0),
        CONSTRAINT [FK_ExaminerMarks_MarkRecommendations_RecommendationId] FOREIGN KEY ([RecommendationId]) REFERENCES [MarkRecommendations] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ExaminerMarks_MarkSheets_MarkSheetId] FOREIGN KEY ([MarkSheetId]) REFERENCES [MarkSheets] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_ExaminerMarks_Questions_QuestionId] FOREIGN KEY ([QuestionId]) REFERENCES [Questions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] ON;
    EXEC(N'INSERT INTO [Permissions] ([Id], [Code], [Description], [Module], [Name])
    VALUES (38, N''Evaluations.View'', N''See AI recommendations, examiner marks and student reports.'', N''Evaluation'', N''View evaluations''),
    (39, N''Evaluations.Run'', N''Send answer books for AI evaluation, or evaluate one again.'', N''Evaluation'', N''Run AI evaluation''),
    (40, N''Evaluations.Mark'', N''Confirm or change the marks of answer books allocated to oneself, and submit them.'', N''Evaluation'', N''Mark answer books'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] ON;
    EXEC(N'INSERT INTO [RolePermissions] ([PermissionId], [RoleId])
    VALUES (38, 1),
    (39, 1),
    (40, 1),
    (38, 2),
    (39, 2),
    (40, 4),
    (38, 5)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE INDEX [IX_EvaluationRuns_AnswerBookId_Id] ON [EvaluationRuns] ([AnswerBookId], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE INDEX [IX_EvaluationRuns_AnswerKeyId] ON [EvaluationRuns] ([AnswerKeyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE INDEX [IX_EvaluationRuns_PaperVersionId] ON [EvaluationRuns] ([PaperVersionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE INDEX [IX_EvaluationRuns_RequestedBy] ON [EvaluationRuns] ([RequestedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE INDEX [IX_EvaluationRuns_RubricId] ON [EvaluationRuns] ([RubricId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE INDEX [IX_EvaluationRuns_Status_Id] ON [EvaluationRuns] ([Status], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_EvaluationRuns_Active] ON [EvaluationRuns] ([AnswerBookId]) WHERE [Status] IN (''Queued'', ''Running'')');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ExaminerMarks_MarkSheetId_QuestionId] ON [ExaminerMarks] ([MarkSheetId], [QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE INDEX [IX_ExaminerMarks_QuestionId] ON [ExaminerMarks] ([QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE INDEX [IX_ExaminerMarks_RecommendationId] ON [ExaminerMarks] ([RecommendationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE INDEX [IX_MarkRecommendations_QuestionId] ON [MarkRecommendations] ([QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MarkRecommendations_RunId_QuestionId] ON [MarkRecommendations] ([RunId], [QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MarkSheets_AnswerBookId] ON [MarkSheets] ([AnswerBookId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE INDEX [IX_MarkSheets_ExaminerId_Status] ON [MarkSheets] ([ExaminerId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE INDEX [IX_MarkSheets_IsActive] ON [MarkSheets] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE INDEX [IX_MarkSheets_PaperVersionId] ON [MarkSheets] ([PaperVersionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    CREATE INDEX [IX_MarkSheets_RubricId] ON [MarkSheets] ([RubricId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_MarkRecommendations_Immutable] ON [dbo].[MarkRecommendations] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        THROW 51000, ''AI recommendations cannot be changed or deleted.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_ExaminerMarks_Locked] ON [dbo].[ExaminerMarks] AFTER INSERT, UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM [dbo].[MarkSheets] s WHERE s.[Status] = ''Submitted''
            AND (s.[Id] IN (SELECT [MarkSheetId] FROM inserted) OR s.[Id] IN (SELECT [MarkSheetId] FROM deleted))) RETURN;
        THROW 51000, ''Submitted marks cannot be changed.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_MarkSheets_Locked] ON [dbo].[MarkSheets] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted WHERE [Status] = ''Submitted'') RETURN;
        THROW 51000, ''Submitted marks cannot be changed.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219065850_AnswerEvaluation'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261219065850_AnswerEvaluation', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219113711_SuperAdminAssignsExaminers'
)
BEGIN
    ALTER TABLE [RolePermissions] DROP CONSTRAINT [CK_RolePermissions_SuperAdminOnly];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219113711_SuperAdminAssignsExaminers'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 30 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219113711_SuperAdminAssignsExaminers'
)
BEGIN
    DELETE FROM [RolePermissions] WHERE [PermissionId] = 30 AND [RoleId] <> 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219113711_SuperAdminAssignsExaminers'
)
BEGIN
    EXEC(N'UPDATE [Roles] SET [Description] = N''Manages examinations, candidates and papers, and approves scanned answer books.''
    WHERE [Id] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219113711_SuperAdminAssignsExaminers'
)
BEGIN
    EXEC(N'ALTER TABLE [RolePermissions] ADD CONSTRAINT [CK_RolePermissions_SuperAdminOnly] CHECK ([RoleId] = 1 OR [PermissionId] NOT IN (3, 30))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219113711_SuperAdminAssignsExaminers'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261219113711_SuperAdminAssignsExaminers', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    ALTER TABLE [EvaluationRuns] ADD [NotBefore] datetime2(3) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    ALTER TABLE [EvaluationRuns] ADD [ReadingId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE TABLE [AnswerReadings] (
        [Id] int NOT NULL IDENTITY,
        [AnswerBookId] int NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [Attempts] int NOT NULL,
        [NotBefore] datetime2(3) NULL,
        [PaperVersionId] int NOT NULL,
        [Engine] nvarchar(100) NULL,
        [Error] nvarchar(500) NULL,
        [InputTokens] bigint NOT NULL,
        [OutputTokens] bigint NOT NULL,
        [PagesSent] nvarchar(500) NOT NULL,
        [PagesWithheld] nvarchar(500) NOT NULL,
        [RequestedBy] int NULL,
        [RequestedAt] datetime2(3) NOT NULL,
        [StartedAt] datetime2(3) NULL,
        [CompletedAt] datetime2(3) NULL,
        [SentForMarkingAt] datetime2(3) NULL,
        [SentForMarkingBy] int NULL,
        CONSTRAINT [PK_AnswerReadings] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AnswerReadings_Completed] CHECK ([Status] <> 'Completed' OR ([CompletedAt] IS NOT NULL AND [Engine] IS NOT NULL)),
        CONSTRAINT [FK_AnswerReadings_AnswerBooks_AnswerBookId] FOREIGN KEY ([AnswerBookId]) REFERENCES [AnswerBooks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerReadings_PaperVersions_PaperVersionId] FOREIGN KEY ([PaperVersionId]) REFERENCES [PaperVersions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerReadings_Users_RequestedBy] FOREIGN KEY ([RequestedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerReadings_Users_SentForMarkingBy] FOREIGN KEY ([SentForMarkingBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE TABLE [EvaluationSettings] (
        [Id] int NOT NULL,
        [ReliableConfidence] decimal(3,2) NOT NULL,
        [AutoConfirmMappings] bit NOT NULL,
        [UpdatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        CONSTRAINT [PK_EvaluationSettings] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_EvaluationSettings_Confidence] CHECK ([ReliableConfidence] >= 0.5 AND [ReliableConfidence] <= 0.99),
        CONSTRAINT [CK_EvaluationSettings_Single] CHECK ([Id] = 1),
        CONSTRAINT [FK_EvaluationSettings_Users_UpdatedBy] FOREIGN KEY ([UpdatedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE TABLE [ReadAnswers] (
        [Id] int NOT NULL IDENTITY,
        [ReadingId] int NOT NULL,
        [Sequence] int NOT NULL,
        [Pages] nvarchar(500) NOT NULL,
        [Transcript] nvarchar(max) NOT NULL,
        [CorrectedTranscript] nvarchar(max) NULL,
        [ReadingConfidence] decimal(4,3) NOT NULL,
        [Note] nvarchar(1000) NULL,
        [SuggestedQuestionId] int NULL,
        [MappingConfidence] decimal(4,3) NOT NULL,
        [QuestionId] int NULL,
        [Status] nvarchar(20) NOT NULL,
        [ReviewedBy] int NULL,
        [ReviewedAt] datetime2(3) NULL,
        CONSTRAINT [PK_ReadAnswers] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ReadAnswers_Confirmed] CHECK ([Status] <> 'Confirmed' OR [QuestionId] IS NOT NULL),
        CONSTRAINT [CK_ReadAnswers_NotAnAnswer] CHECK ([Status] <> 'NotAnAnswer' OR [QuestionId] IS NULL),
        CONSTRAINT [FK_ReadAnswers_AnswerReadings_ReadingId] FOREIGN KEY ([ReadingId]) REFERENCES [AnswerReadings] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ReadAnswers_Questions_QuestionId] FOREIGN KEY ([QuestionId]) REFERENCES [Questions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ReadAnswers_Questions_SuggestedQuestionId] FOREIGN KEY ([SuggestedQuestionId]) REFERENCES [Questions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ReadAnswers_Users_ReviewedBy] FOREIGN KEY ([ReviewedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE TABLE [ReadAnswerChanges] (
        [Id] int NOT NULL IDENTITY,
        [ReadAnswerId] int NOT NULL,
        [ChangedBy] int NOT NULL,
        [ChangedAt] datetime2(3) NOT NULL,
        [FromQuestionId] int NULL,
        [ToQuestionId] int NULL,
        [FromStatus] nvarchar(20) NOT NULL,
        [ToStatus] nvarchar(20) NOT NULL,
        [TranscriptBefore] nvarchar(max) NULL,
        [TranscriptAfter] nvarchar(max) NULL,
        [Reason] nvarchar(500) NULL,
        CONSTRAINT [PK_ReadAnswerChanges] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ReadAnswerChanges_Questions_FromQuestionId] FOREIGN KEY ([FromQuestionId]) REFERENCES [Questions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ReadAnswerChanges_Questions_ToQuestionId] FOREIGN KEY ([ToQuestionId]) REFERENCES [Questions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ReadAnswerChanges_ReadAnswers_ReadAnswerId] FOREIGN KEY ([ReadAnswerId]) REFERENCES [ReadAnswers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ReadAnswerChanges_Users_ChangedBy] FOREIGN KEY ([ChangedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AutoConfirmMappings', N'ReliableConfidence', N'UpdatedAt', N'UpdatedBy') AND [object_id] = OBJECT_ID(N'[EvaluationSettings]'))
        SET IDENTITY_INSERT [EvaluationSettings] ON;
    EXEC(N'INSERT INTO [EvaluationSettings] ([Id], [AutoConfirmMappings], [ReliableConfidence], [UpdatedAt], [UpdatedBy])
    VALUES (1, CAST(1 AS bit), 0.85, NULL, NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AutoConfirmMappings', N'ReliableConfidence', N'UpdatedAt', N'UpdatedBy') AND [object_id] = OBJECT_ID(N'[EvaluationSettings]'))
        SET IDENTITY_INSERT [EvaluationSettings] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    EXEC(N'UPDATE [Permissions] SET [Description] = N''Send answer books for AI evaluation, check which question each answer belongs to, and send them for marking.''
    WHERE [Id] = 39;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] ON;
    EXEC(N'INSERT INTO [Permissions] ([Id], [Code], [Description], [Module], [Name])
    VALUES (41, N''Evaluations.Configure'', N''Set the confidence below which AI results go to a person.'', N''Evaluation'', N''Configure evaluation'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] ON;
    EXEC(N'INSERT INTO [RolePermissions] ([PermissionId], [RoleId])
    VALUES (41, 1)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE INDEX [IX_EvaluationRuns_ReadingId] ON [EvaluationRuns] ([ReadingId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE INDEX [IX_AnswerReadings_AnswerBookId_Id] ON [AnswerReadings] ([AnswerBookId], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE INDEX [IX_AnswerReadings_PaperVersionId] ON [AnswerReadings] ([PaperVersionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE INDEX [IX_AnswerReadings_RequestedBy] ON [AnswerReadings] ([RequestedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE INDEX [IX_AnswerReadings_SentForMarkingBy] ON [AnswerReadings] ([SentForMarkingBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE INDEX [IX_AnswerReadings_Status_Id] ON [AnswerReadings] ([Status], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_AnswerReadings_Active] ON [AnswerReadings] ([AnswerBookId]) WHERE [Status] IN (''Queued'', ''Running'')');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE INDEX [IX_EvaluationSettings_UpdatedBy] ON [EvaluationSettings] ([UpdatedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE INDEX [IX_ReadAnswerChanges_ChangedBy] ON [ReadAnswerChanges] ([ChangedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE INDEX [IX_ReadAnswerChanges_FromQuestionId] ON [ReadAnswerChanges] ([FromQuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE INDEX [IX_ReadAnswerChanges_ReadAnswerId_Id] ON [ReadAnswerChanges] ([ReadAnswerId], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE INDEX [IX_ReadAnswerChanges_ToQuestionId] ON [ReadAnswerChanges] ([ToQuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE INDEX [IX_ReadAnswers_QuestionId] ON [ReadAnswers] ([QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ReadAnswers_ReadingId_Sequence] ON [ReadAnswers] ([ReadingId], [Sequence]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE INDEX [IX_ReadAnswers_ReadingId_Status] ON [ReadAnswers] ([ReadingId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE INDEX [IX_ReadAnswers_ReviewedBy] ON [ReadAnswers] ([ReviewedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    CREATE INDEX [IX_ReadAnswers_SuggestedQuestionId] ON [ReadAnswers] ([SuggestedQuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    ALTER TABLE [EvaluationRuns] ADD CONSTRAINT [FK_EvaluationRuns_AnswerReadings_ReadingId] FOREIGN KEY ([ReadingId]) REFERENCES [AnswerReadings] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_ReadAnswers_KeepOriginal] ON [dbo].[ReadAnswers] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        IF NOT EXISTS (SELECT 1 FROM inserted) THROW 51000, ''What the AI read cannot be deleted.'', 1;
        IF UPDATE([ReadingId]) OR UPDATE([Sequence]) OR UPDATE([Pages]) OR UPDATE([Transcript]) OR UPDATE([ReadingConfidence])
            OR UPDATE([SuggestedQuestionId]) OR UPDATE([MappingConfidence]) OR UPDATE([Note])
            THROW 51000, ''What the AI read cannot be changed. Store a correction beside it.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_ReadAnswerChanges_Immutable] ON [dbo].[ReadAnswerChanges] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        THROW 51000, ''The history of answer checks cannot be changed or deleted.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222093655_AnswerReadingAndMapping'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261222093655_AnswerReadingAndMapping', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    CREATE TABLE [UserDuties] (
        [UserId] int NOT NULL,
        [Duty] nvarchar(20) NOT NULL,
        [AssignedAt] datetime2(3) NOT NULL,
        [AssignedBy] int NULL,
        CONSTRAINT [PK_UserDuties] PRIMARY KEY ([UserId], [Duty]),
        CONSTRAINT [FK_UserDuties_Users_AssignedBy] FOREIGN KEY ([AssignedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_UserDuties_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    INSERT INTO [UserDuties] ([UserId], [Duty], [AssignedAt], [AssignedBy])
    SELECT DISTINCT ur.[UserId], d.[Duty], SYSUTCDATETIME(), NULL
    FROM [UserRoles] ur
    JOIN (VALUES (2, N'Papers'), (2, N'BookApproval'), (2, N'AiEvaluation'), (3, N'Scanning'), (4, N'PhysicalControl')) d([RoleId], [Duty]) ON d.[RoleId] = ur.[RoleId];
    INSERT INTO [UserRoles] ([UserId], [RoleId], [AssignedAt], [AssignedBy])
    SELECT DISTINCT ur.[UserId], 2, SYSUTCDATETIME(), NULL FROM [UserRoles] ur
    WHERE ur.[RoleId] IN (3, 4, 5) AND NOT EXISTS (SELECT 1 FROM [UserRoles] x WHERE x.[UserId] = ur.[UserId] AND x.[RoleId] = 2);
    DELETE FROM [UserRoles] WHERE [RoleId] IN (3, 4, 5);
    DELETE FROM [RolePermissions] WHERE [RoleId] IN (3, 4, 5) OR [PermissionId] IN (29, 30, 31);
    -- The Exam Admin role keeps looking only; papers, candidates and scanning come with duties.
    DELETE FROM [RolePermissions] WHERE [RoleId] = 2 AND [PermissionId] IN (16, 20, 23, 26, 32);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    ALTER TABLE [MarkSheets] DROP CONSTRAINT [FK_MarkSheets_Users_ExaminerId];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    ALTER TABLE [RolePermissions] DROP CONSTRAINT [CK_RolePermissions_SuperAdminOnly];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    DROP INDEX [IX_MarkSheets_AnswerBookId] ON [MarkSheets];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 29 AND [RoleId] = 1;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 30 AND [RoleId] = 1;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 31 AND [RoleId] = 1;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 15 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 17 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 19 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 21 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 22 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 24 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 25 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 27 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 28 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 29 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 34 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 35 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 36 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 37 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 39 AND [RoleId] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 1 AND [RoleId] = 3;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 32 AND [RoleId] = 3;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 33 AND [RoleId] = 3;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 34 AND [RoleId] = 3;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 1 AND [RoleId] = 4;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 31 AND [RoleId] = 4;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 40 AND [RoleId] = 4;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 1 AND [RoleId] = 5;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 14 AND [RoleId] = 5;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 18 AND [RoleId] = 5;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 20 AND [RoleId] = 5;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 23 AND [RoleId] = 5;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 24 AND [RoleId] = 5;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 26 AND [RoleId] = 5;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 27 AND [RoleId] = 5;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 28 AND [RoleId] = 5;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 29 AND [RoleId] = 5;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [RolePermissions]
    WHERE [PermissionId] = 38 AND [RoleId] = 5;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [Permissions]
    WHERE [Id] = 29;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [Permissions]
    WHERE [Id] = 30;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [Permissions]
    WHERE [Id] = 31;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [Roles]
    WHERE [Id] = 3;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [Roles]
    WHERE [Id] = 4;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'DELETE FROM [Roles]
    WHERE [Id] = 5;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC sp_rename N'[MarkSheets].[ExaminerId]', N'ReviewerId', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC sp_rename N'[MarkSheets].[IX_MarkSheets_ExaminerId_Status]', N'IX_MarkSheets_ReviewerId_Status', 'INDEX';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    ALTER TABLE [EvaluationRuns] ADD [CheckProblems] nvarchar(4000) NOT NULL DEFAULT N'[]';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    ALTER TABLE [EvaluationRuns] ADD [ChecksAcceptedAt] datetime2(3) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    ALTER TABLE [EvaluationRuns] ADD [ChecksAcceptedBy] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    ALTER TABLE [EvaluationRuns] ADD [ChecksNote] nvarchar(1000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    ALTER TABLE [EvaluationRuns] ADD [ChecksPassed] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'UPDATE [Permissions] SET [Description] = N''See AI recommendations, final marks and student reports.''
    WHERE [Id] = 38;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'UPDATE [Permissions] SET [Description] = N''Check the AI''''s marks question by question, change a mark with a reason, and approve or reject the book. Never a book one scanned or evaluated.'', [Name] = N''Physical Examination Control''
    WHERE [Id] = 40;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'UPDATE [Roles] SET [Description] = N''Runs examinations: papers, scanning, AI evaluation and Physical Examination Control, as far as the duties a Super Admin gives allow.''
    WHERE [Id] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'ALTER TABLE [RolePermissions] ADD CONSTRAINT [CK_RolePermissions_SuperAdminOnly] CHECK ([RoleId] = 1 OR [PermissionId] NOT IN (3))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MarkSheets_AnswerBookId] ON [MarkSheets] ([AnswerBookId]) WHERE [Status] <> ''Rejected''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'ALTER TABLE [MarkSheets] ADD CONSTRAINT [CK_MarkSheets_Rejected] CHECK ([Status] <> ''Rejected'' OR ([SubmittedAt] IS NOT NULL AND [Comment] IS NOT NULL))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    CREATE INDEX [IX_EvaluationRuns_ChecksAcceptedBy] ON [EvaluationRuns] ([ChecksAcceptedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'ALTER TABLE [EvaluationRuns] ADD CONSTRAINT [CK_EvaluationRuns_ChecksAccepted] CHECK ([ChecksAcceptedAt] IS NULL OR ([ChecksAcceptedBy] IS NOT NULL AND [ChecksNote] IS NOT NULL))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    CREATE INDEX [IX_UserDuties_AssignedBy] ON [UserDuties] ([AssignedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    ALTER TABLE [EvaluationRuns] ADD CONSTRAINT [FK_EvaluationRuns_Users_ChecksAcceptedBy] FOREIGN KEY ([ChecksAcceptedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    ALTER TABLE [MarkSheets] ADD CONSTRAINT [FK_MarkSheets_Users_ReviewerId] FOREIGN KEY ([ReviewerId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    UPDATE [EvaluationRuns] SET [ChecksPassed] = 1 WHERE [Status] = 'Completed';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'ALTER TRIGGER [dbo].[TR_ExaminerMarks_Locked] ON [dbo].[ExaminerMarks] AFTER INSERT, UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM [dbo].[MarkSheets] s WHERE s.[Status] IN (''Submitted'', ''Rejected'')
            AND (s.[Id] IN (SELECT [MarkSheetId] FROM inserted) OR s.[Id] IN (SELECT [MarkSheetId] FROM deleted))) RETURN;
        THROW 51000, ''Approved or rejected marks cannot be changed.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    EXEC(N'ALTER TRIGGER [dbo].[TR_MarkSheets_Locked] ON [dbo].[MarkSheets] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted WHERE [Status] IN (''Submitted'', ''Rejected'')) RETURN;
        THROW 51000, ''Approved or rejected marks cannot be changed.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222105644_TwoRolesAndPhysicalControl'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261222105644_TwoRolesAndPhysicalControl', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    DROP INDEX [IX_ScannedFiles_Sha256] ON [ScannedFiles];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    ALTER TABLE [ScannedFiles] ADD [FromPage] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    ALTER TABLE [ScannedFiles] ADD [Kind] nvarchar(20) NOT NULL DEFAULT N'Book';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    ALTER TABLE [ScannedFiles] ADD [PageBarcode] nvarchar(60) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    ALTER TABLE [ScannedFiles] ADD [PageNumber] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    ALTER TABLE [ScannedFiles] ADD [SourceFileId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    CREATE TABLE [AnswerKeyFiles] (
        [Id] int NOT NULL IDENTITY,
        [AnswerKeyId] int NOT NULL,
        [FileName] nvarchar(200) NOT NULL,
        [ContentType] nvarchar(50) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [PageCount] int NOT NULL,
        [Sha256] char(64) NOT NULL,
        [StorageKey] nvarchar(100) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [Error] nvarchar(500) NULL,
        [Engine] nvarchar(200) NULL,
        [MeanConfidence] decimal(4,3) NULL,
        [ReadAt] datetime2(3) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_AnswerKeyFiles] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AnswerKeyFiles_AnswerKeys_AnswerKeyId] FOREIGN KEY ([AnswerKeyId]) REFERENCES [AnswerKeys] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    CREATE TABLE [AnswerKeySuggestions] (
        [Id] int NOT NULL IDENTITY,
        [FileId] int NOT NULL,
        [QuestionId] int NOT NULL,
        [Text] nvarchar(max) NOT NULL,
        [NumericalAnswer] decimal(18,6) NULL,
        [Unit] nvarchar(30) NULL,
        [Confidence] decimal(4,3) NOT NULL,
        [Page] int NULL,
        [Note] nvarchar(300) NULL,
        [UsedAt] datetime2(3) NULL,
        [UsedBy] int NULL,
        CONSTRAINT [PK_AnswerKeySuggestions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AnswerKeySuggestions_AnswerKeyFiles_FileId] FOREIGN KEY ([FileId]) REFERENCES [AnswerKeyFiles] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AnswerKeySuggestions_Questions_QuestionId] FOREIGN KEY ([QuestionId]) REFERENCES [Questions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AnswerKeySuggestions_Users_UsedBy] FOREIGN KEY ([UsedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ScannedFiles_Sha256_Kind_FromPage] ON [ScannedFiles] ([Sha256], [Kind], [FromPage]) WHERE [Status] <> ''Removed''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    CREATE INDEX [IX_ScannedFiles_SourceFileId] ON [ScannedFiles] ([SourceFileId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    EXEC(N'ALTER TABLE [ScannedFiles] ADD CONSTRAINT [CK_ScannedFiles_Pages] CHECK ([FromPage] >= 1 AND [PageCount] >= 0)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AnswerKeyFiles_AnswerKeyId_Sha256] ON [AnswerKeyFiles] ([AnswerKeyId], [Sha256]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    CREATE INDEX [IX_AnswerKeyFiles_IsActive] ON [AnswerKeyFiles] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    CREATE INDEX [IX_AnswerKeyFiles_Status] ON [AnswerKeyFiles] ([Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AnswerKeySuggestions_FileId_QuestionId] ON [AnswerKeySuggestions] ([FileId], [QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    CREATE INDEX [IX_AnswerKeySuggestions_QuestionId] ON [AnswerKeySuggestions] ([QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    CREATE INDEX [IX_AnswerKeySuggestions_UsedBy] ON [AnswerKeySuggestions] ([UsedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    ALTER TABLE [ScannedFiles] ADD CONSTRAINT [FK_ScannedFiles_ScannedFiles_SourceFileId] FOREIGN KEY ([SourceFileId]) REFERENCES [ScannedFiles] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223162326_SeparateScanStepsAndKeyFiles'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261223162326_SeparateScanStepsAndKeyFiles', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    DROP TABLE [UserDuties];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    ALTER TABLE [RolePermissions] DROP CONSTRAINT [CK_RolePermissions_SuperAdminOnly];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    ALTER TABLE [MarkSheets] ADD [DecidedBy] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    ALTER TABLE [ExaminerMarks] ADD [MarkedBy] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    EXEC(N'UPDATE [Permissions] SET [Description] = N''Check the AI''''s marks question by question and change a mark with a reason.''
    WHERE [Id] = 40;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] ON;
    EXEC(N'INSERT INTO [Permissions] ([Id], [Code], [Description], [Module], [Name])
    VALUES (42, N''Evaluations.Approve'', N''Approve the checked marks of a book, which makes them final, or send it back. Never a book one worked on or marked.'', N''Evaluation'', N''Approve final marks'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    INSERT INTO [RolePermissions] ([RoleId], [PermissionId]) SELECT 2, p.[Id] FROM [Permissions] p WHERE p.[Id] IN (15, 16, 17, 19, 20, 21, 23, 24, 26, 27, 32, 33, 34, 35, 37, 39, 40) AND NOT EXISTS (SELECT 1 FROM [RolePermissions] x WHERE x.[RoleId] = 2 AND x.[PermissionId] = p.[Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    DELETE FROM [RolePermissions] WHERE [RoleId] <> 1 AND [PermissionId] IN (3, 22, 25, 28, 36, 42);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    EXEC(N'UPDATE [Roles] SET [Description] = N''Does all examination work and checking: papers, answer keys, rubrics, scanning, AI evaluation and checking marks. A Super Admin approves.''
    WHERE [Id] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] ON;
    EXEC(N'INSERT INTO [RolePermissions] ([PermissionId], [RoleId])
    VALUES (42, 1)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    EXEC(N'ALTER TABLE [RolePermissions] ADD CONSTRAINT [CK_RolePermissions_SuperAdminOnly] CHECK ([RoleId] = 1 OR [PermissionId] NOT IN (3, 22, 25, 28, 36, 42))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    CREATE INDEX [IX_MarkSheets_DecidedBy] ON [MarkSheets] ([DecidedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    CREATE INDEX [IX_ExaminerMarks_MarkedBy] ON [ExaminerMarks] ([MarkedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    ALTER TABLE [ExaminerMarks] ADD CONSTRAINT [FK_ExaminerMarks_Users_MarkedBy] FOREIGN KEY ([MarkedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    ALTER TABLE [MarkSheets] ADD CONSTRAINT [FK_MarkSheets_Users_DecidedBy] FOREIGN KEY ([DecidedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    DISABLE TRIGGER [dbo].[TR_MarkSheets_Locked] ON [dbo].[MarkSheets];
    DISABLE TRIGGER [dbo].[TR_ExaminerMarks_Locked] ON [dbo].[ExaminerMarks];
    UPDATE [MarkSheets] SET [DecidedBy] = [ReviewerId] WHERE [Status] IN ('Submitted', 'Rejected');
    UPDATE m SET m.[MarkedBy] = s.[ReviewerId] FROM [ExaminerMarks] m JOIN [MarkSheets] s ON s.[Id] = m.[MarkSheetId];
    ENABLE TRIGGER [dbo].[TR_ExaminerMarks_Locked] ON [dbo].[ExaminerMarks];
    ENABLE TRIGGER [dbo].[TR_MarkSheets_Locked] ON [dbo].[MarkSheets];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226141228_TwoUserModel'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261226141228_TwoUserModel', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE TABLE [ResultBatches] (
        [Id] int NOT NULL IDENTITY,
        [Number] nvarchar(20) NOT NULL,
        [ExaminationId] int NOT NULL,
        [TechnologyId] int NULL,
        [Status] nvarchar(20) NOT NULL,
        [CompiledAt] datetime2(3) NOT NULL,
        [CompiledBy] int NOT NULL,
        [Candidates] int NOT NULL,
        [Completed] int NOT NULL,
        [ValidationPassed] bit NULL,
        [ValidatedAt] datetime2(3) NULL,
        [DiscardReason] nvarchar(1000) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ResultBatches] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ResultBatches_Discarded] CHECK ([Status] <> 'Discarded' OR [DiscardReason] IS NOT NULL),
        CONSTRAINT [FK_ResultBatches_Examinations_ExaminationId] FOREIGN KEY ([ExaminationId]) REFERENCES [Examinations] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ResultBatches_Technologies_TechnologyId] FOREIGN KEY ([TechnologyId]) REFERENCES [Technologies] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ResultBatches_Users_CompiledBy] FOREIGN KEY ([CompiledBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE TABLE [CandidateResults] (
        [Id] int NOT NULL IDENTITY,
        [BatchId] int NOT NULL,
        [RegistrationId] int NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [ObtainedMarks] decimal(8,2) NULL,
        [MaximumMarks] decimal(8,2) NOT NULL,
        [Percentage] decimal(7,4) NULL,
        [CompiledAt] datetime2(3) NOT NULL,
        CONSTRAINT [PK_CandidateResults] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CandidateResults_Marks] CHECK ([ObtainedMarks] IS NULL OR ([ObtainedMarks] >= 0 AND [ObtainedMarks] <= [MaximumMarks])),
        CONSTRAINT [CK_CandidateResults_Percentage] CHECK ([Percentage] IS NULL OR ([Percentage] >= 0 AND [Percentage] <= 100)),
        CONSTRAINT [FK_CandidateResults_ExamRegistrations_RegistrationId] FOREIGN KEY ([RegistrationId]) REFERENCES [ExamRegistrations] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CandidateResults_ResultBatches_BatchId] FOREIGN KEY ([BatchId]) REFERENCES [ResultBatches] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE TABLE [ResultValidationRuns] (
        [Id] int NOT NULL IDENTITY,
        [BatchId] int NOT NULL,
        [RunAt] datetime2(3) NOT NULL,
        [RunBy] int NOT NULL,
        [Passed] bit NOT NULL,
        [Checks] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_ResultValidationRuns] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ResultValidationRuns_ResultBatches_BatchId] FOREIGN KEY ([BatchId]) REFERENCES [ResultBatches] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_ResultValidationRuns_Users_RunBy] FOREIGN KEY ([RunBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE TABLE [CandidateSubjectResults] (
        [Id] int NOT NULL IDENTITY,
        [CandidateResultId] int NOT NULL,
        [RegistrationSubjectId] int NOT NULL,
        [ExaminationSubjectId] int NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [MarkSheetId] int NULL,
        [AnswerBookId] int NULL,
        [ObtainedMarks] decimal(6,2) NULL,
        [PaperMaximumMarks] decimal(6,2) NULL,
        [MaximumMarks] decimal(6,2) NOT NULL,
        [ApprovedAt] datetime2(3) NULL,
        [ApprovedBy] int NULL,
        [Note] nvarchar(500) NULL,
        CONSTRAINT [PK_CandidateSubjectResults] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CandidateSubjectResults_Marks] CHECK ([ObtainedMarks] IS NULL OR [ObtainedMarks] >= 0),
        CONSTRAINT [FK_CandidateSubjectResults_AnswerBooks_AnswerBookId] FOREIGN KEY ([AnswerBookId]) REFERENCES [AnswerBooks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CandidateSubjectResults_CandidateResults_CandidateResultId] FOREIGN KEY ([CandidateResultId]) REFERENCES [CandidateResults] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_CandidateSubjectResults_ExaminationSubjects_ExaminationSubjectId] FOREIGN KEY ([ExaminationSubjectId]) REFERENCES [ExaminationSubjects] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CandidateSubjectResults_MarkSheets_MarkSheetId] FOREIGN KEY ([MarkSheetId]) REFERENCES [MarkSheets] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CandidateSubjectResults_RegistrationSubjects_RegistrationSubjectId] FOREIGN KEY ([RegistrationSubjectId]) REFERENCES [RegistrationSubjects] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CandidateSubjectResults_Users_ApprovedBy] FOREIGN KEY ([ApprovedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE TABLE [ResultValidationExceptions] (
        [Id] int NOT NULL IDENTITY,
        [RunId] int NOT NULL,
        [CandidateResultId] int NULL,
        [SubjectResultId] int NULL,
        [RollNumber] nvarchar(30) NULL,
        [SubjectCode] nvarchar(30) NULL,
        [Category] nvarchar(30) NOT NULL,
        [Check] nvarchar(30) NOT NULL,
        [Message] nvarchar(500) NOT NULL,
        CONSTRAINT [PK_ResultValidationExceptions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ResultValidationExceptions_ResultValidationRuns_RunId] FOREIGN KEY ([RunId]) REFERENCES [ResultValidationRuns] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] ON;
    EXEC(N'INSERT INTO [Permissions] ([Id], [Code], [Description], [Module], [Name])
    VALUES (43, N''Results.View'', N''See approved subject marks, compiled results and their validation.'', N''Results'', N''View results''),
    (44, N''Results.Compile'', N''Compile candidate results from approved marks, recompile, validate, export and discard draft batches.'', N''Results'', N''Compile results'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] ON;
    EXEC(N'INSERT INTO [RolePermissions] ([PermissionId], [RoleId])
    VALUES (43, 1),
    (44, 1),
    (43, 2),
    (44, 2)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CandidateResults_BatchId_RegistrationId] ON [CandidateResults] ([BatchId], [RegistrationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE INDEX [IX_CandidateResults_RegistrationId] ON [CandidateResults] ([RegistrationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE INDEX [IX_CandidateSubjectResults_AnswerBookId] ON [CandidateSubjectResults] ([AnswerBookId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE INDEX [IX_CandidateSubjectResults_ApprovedBy] ON [CandidateSubjectResults] ([ApprovedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CandidateSubjectResults_CandidateResultId_RegistrationSubjectId] ON [CandidateSubjectResults] ([CandidateResultId], [RegistrationSubjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE INDEX [IX_CandidateSubjectResults_ExaminationSubjectId] ON [CandidateSubjectResults] ([ExaminationSubjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE INDEX [IX_CandidateSubjectResults_MarkSheetId] ON [CandidateSubjectResults] ([MarkSheetId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE INDEX [IX_CandidateSubjectResults_RegistrationSubjectId] ON [CandidateSubjectResults] ([RegistrationSubjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE INDEX [IX_ResultBatches_CompiledBy] ON [ResultBatches] ([CompiledBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE INDEX [IX_ResultBatches_ExaminationId_Status] ON [ResultBatches] ([ExaminationId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE INDEX [IX_ResultBatches_IsActive] ON [ResultBatches] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ResultBatches_Number] ON [ResultBatches] ([Number]) WHERE [Number] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE INDEX [IX_ResultBatches_TechnologyId] ON [ResultBatches] ([TechnologyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE INDEX [IX_ResultValidationExceptions_RunId_Category] ON [ResultValidationExceptions] ([RunId], [Category]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE INDEX [IX_ResultValidationRuns_BatchId_RunAt] ON [ResultValidationRuns] ([BatchId], [RunAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    CREATE INDEX [IX_ResultValidationRuns_RunBy] ON [ResultValidationRuns] ([RunBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261226152345_ResultCompilation'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261226152345_ResultCompilation', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    ALTER TABLE [RolePermissions] DROP CONSTRAINT [CK_RolePermissions_SuperAdminOnly];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    ALTER TABLE [Users] ADD [DeletedAt] datetime2(3) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    ALTER TABLE [Users] ADD [DeletedBy] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    CREATE TABLE [FrontPageScans] (
        [Id] int NOT NULL IDENTITY,
        [Number] nvarchar(20) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [FileName] nvarchar(200) NOT NULL,
        [ContentType] nvarchar(50) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [Sha256] char(64) NOT NULL,
        [StorageKey] nvarchar(100) NOT NULL,
        [Engine] nvarchar(100) NULL,
        [ReadError] nvarchar(500) NULL,
        [ReadMilliseconds] int NOT NULL,
        [Barcode] nvarchar(60) NULL,
        [SerialNumber] nvarchar(60) NULL,
        [RollNumber] nvarchar(20) NULL,
        [SubjectCode] nvarchar(30) NULL,
        [SameRollAndSubjectAccepted] bit NOT NULL,
        [SavedAt] datetime2(3) NULL,
        [SavedBy] int NULL,
        [CancelledAt] datetime2(3) NULL,
        [CancelledBy] int NULL,
        [CancelReason] nvarchar(500) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_FrontPageScans] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_FrontPageScans_Cancelled] CHECK ([Status] <> 'Cancelled' OR [CancelledAt] IS NOT NULL),
        CONSTRAINT [CK_FrontPageScans_Saved] CHECK ([Status] <> 'Saved' OR ([SavedAt] IS NOT NULL AND [RollNumber] IS NOT NULL AND ([Barcode] IS NOT NULL OR [SerialNumber] IS NOT NULL))),
        CONSTRAINT [FK_FrontPageScans_Users_CancelledBy] FOREIGN KEY ([CancelledBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_FrontPageScans_Users_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_FrontPageScans_Users_SavedBy] FOREIGN KEY ([SavedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    CREATE TABLE [UserPermissions] (
        [UserId] int NOT NULL,
        [PermissionId] int NOT NULL,
        [GrantedAt] datetime2(3) NOT NULL,
        [GrantedBy] int NULL,
        CONSTRAINT [PK_UserPermissions] PRIMARY KEY ([UserId], [PermissionId]),
        CONSTRAINT [CK_UserPermissions_NeverSuperAdminOnly] CHECK ([PermissionId] NOT IN (3, 22, 25, 28, 36, 42, 47, 48)),
        CONSTRAINT [FK_UserPermissions_Permissions_PermissionId] FOREIGN KEY ([PermissionId]) REFERENCES [Permissions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_UserPermissions_Users_GrantedBy] FOREIGN KEY ([GrantedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_UserPermissions_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    CREATE TABLE [FrontPageFieldValues] (
        [Id] int NOT NULL IDENTITY,
        [FrontPageScanId] int NOT NULL,
        [Field] nvarchar(30) NOT NULL,
        [ExtractedValue] nvarchar(300) NULL,
        [Confidence] float NOT NULL,
        [State] nvarchar(20) NOT NULL,
        [Evidence] nvarchar(500) NULL,
        [Value] nvarchar(300) NULL,
        [Corrected] bit NOT NULL,
        [Checked] bit NOT NULL,
        CONSTRAINT [PK_FrontPageFieldValues] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_FrontPageFieldValues_Confidence] CHECK ([Confidence] >= 0 AND [Confidence] <= 1),
        CONSTRAINT [FK_FrontPageFieldValues_FrontPageScans_FrontPageScanId] FOREIGN KEY ([FrontPageScanId]) REFERENCES [FrontPageScans] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] ON;
    EXEC(N'INSERT INTO [Permissions] ([Id], [Code], [Description], [Module], [Name])
    VALUES (45, N''FrontPages.View'', N''See scanned answer-sheet front pages, their images and the details saved from them.'', N''Front page scanning'', N''View front pages''),
    (46, N''FrontPages.Scan'', N''Upload a front-page image, correct the details read from it, and confirm and save it.'', N''Front page scanning'', N''Scan front pages''),
    (47, N''Users.ManagePermissions'', N''Decide which modules and operations each Exam Admin may use.'', N''Users'', N''Choose Exam Admin permissions''),
    (48, N''Users.Delete'', N''Delete an account that has never done any work. Accounts with work can only be deactivated.'', N''Users'', N''Delete users'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    EXEC(N'UPDATE [Roles] SET [Description] = N''Does the examination work a Super Admin allows: front pages, papers, answer keys, rubrics, scanning, AI evaluation and checking marks. A Super Admin approves.''
    WHERE [Id] = 2;
    SELECT @@ROWCOUNT');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] ON;
    EXEC(N'INSERT INTO [RolePermissions] ([PermissionId], [RoleId])
    VALUES (45, 1),
    (46, 1),
    (47, 1),
    (48, 1),
    (45, 2),
    (46, 2)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    EXEC(N'ALTER TABLE [RolePermissions] ADD CONSTRAINT [CK_RolePermissions_SuperAdminOnly] CHECK ([RoleId] = 1 OR [PermissionId] NOT IN (3, 22, 25, 28, 36, 42, 47, 48))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    CREATE UNIQUE INDEX [IX_FrontPageFieldValues_FrontPageScanId_Field] ON [FrontPageFieldValues] ([FrontPageScanId], [Field]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    CREATE INDEX [IX_FrontPageScans_CancelledBy] ON [FrontPageScans] ([CancelledBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    CREATE INDEX [IX_FrontPageScans_CreatedBy] ON [FrontPageScans] ([CreatedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    CREATE INDEX [IX_FrontPageScans_IsActive] ON [FrontPageScans] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_FrontPageScans_Number] ON [FrontPageScans] ([Number]) WHERE [Number] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    CREATE INDEX [IX_FrontPageScans_RollNumber_SubjectCode] ON [FrontPageScans] ([RollNumber], [SubjectCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    CREATE INDEX [IX_FrontPageScans_SavedBy] ON [FrontPageScans] ([SavedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    CREATE INDEX [IX_FrontPageScans_Status_CreatedAt] ON [FrontPageScans] ([Status], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_FrontPageScans_OpenImage] ON [FrontPageScans] ([Sha256]) WHERE [Status] <> ''Cancelled''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_FrontPageScans_SavedBarcode] ON [FrontPageScans] ([Barcode]) WHERE [Status] = ''Saved'' AND [Barcode] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_FrontPageScans_SavedSerial] ON [FrontPageScans] ([SerialNumber]) WHERE [Status] = ''Saved'' AND [SerialNumber] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    CREATE INDEX [IX_UserPermissions_GrantedBy] ON [UserPermissions] ([GrantedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    CREATE INDEX [IX_UserPermissions_PermissionId] ON [UserPermissions] ([PermissionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    INSERT INTO [UserPermissions] ([UserId], [PermissionId], [GrantedAt], [GrantedBy])
    SELECT ur.[UserId], rp.[PermissionId], SYSUTCDATETIME(), NULL
    FROM [UserRoles] ur
    JOIN [RolePermissions] rp ON rp.[RoleId] = ur.[RoleId]
    JOIN [Users] u ON u.[Id] = ur.[UserId]
    WHERE ur.[RoleId] = 2 AND u.[DeletedAt] IS NULL AND rp.[PermissionId] NOT IN (3, 22, 25, 28, 36, 42, 47, 48);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_FrontPageScans_Locked] ON [dbo].[FrontPageScans] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted WHERE [Status] = ''Saved'') RETURN;
        THROW 51000, ''A saved front page cannot be changed or deleted.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_FrontPageFieldValues_Locked] ON [dbo].[FrontPageFieldValues] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted d JOIN [dbo].[FrontPageScans] s ON s.[Id] = d.[FrontPageScanId] WHERE s.[Status] = ''Saved'') RETURN;
        THROW 51000, ''The details of a saved front page cannot be changed or deleted.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073636_ExamAdminPermissionsAndFrontPages'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261230073636_ExamAdminPermissionsAndFrontPages', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE TABLE [CheckingQuestionPapers] (
        [Id] int NOT NULL IDENTITY,
        [Number] nvarchar(20) NOT NULL,
        [SubjectCode] nvarchar(30) NOT NULL,
        [ExaminationName] nvarchar(150) NULL,
        [Version] int NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [FileName] nvarchar(200) NOT NULL,
        [ContentType] nvarchar(50) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [PageCount] int NOT NULL,
        [Sha256] char(64) NOT NULL,
        [StorageKey] nvarchar(100) NOT NULL,
        [Engine] nvarchar(100) NULL,
        [ReadError] nvarchar(500) NULL,
        [ReadMilliseconds] int NOT NULL,
        [Instructions] nvarchar(1000) NULL,
        [ReadyAt] datetime2(3) NULL,
        [ReadyBy] int NULL,
        [ReplacedAt] datetime2(3) NULL,
        [ReplacedBy] int NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_CheckingQuestionPapers] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CheckingQuestionPapers_Ready] CHECK ([Status] <> 'Ready' OR ([ReadyAt] IS NOT NULL AND [ReadyBy] IS NOT NULL)),
        CONSTRAINT [CK_CheckingQuestionPapers_Replaced] CHECK ([Status] <> 'Replaced' OR ([ReplacedAt] IS NOT NULL AND [ReplacedBy] IS NOT NULL)),
        CONSTRAINT [CK_CheckingQuestionPapers_Version] CHECK ([Version] >= 1),
        CONSTRAINT [FK_CheckingQuestionPapers_Users_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CheckingQuestionPapers_Users_ReadyBy] FOREIGN KEY ([ReadyBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CheckingQuestionPapers_Users_ReplacedBy] FOREIGN KEY ([ReplacedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE TABLE [CheckingQuestions] (
        [Id] int NOT NULL IDENTITY,
        [CheckingQuestionPaperId] int NOT NULL,
        [Sequence] int NOT NULL,
        [Part] nvarchar(100) NOT NULL,
        [PartAttemptCount] int NULL,
        [Number] nvarchar(20) NOT NULL,
        [Text] nvarchar(4000) NOT NULL,
        [Marks] decimal(6,2) NOT NULL,
        [Confidence] float NOT NULL,
        [ReviewReason] nvarchar(500) NULL,
        [Checked] bit NOT NULL,
        [Corrected] bit NOT NULL,
        CONSTRAINT [PK_CheckingQuestions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CheckingQuestions_Attempt] CHECK ([PartAttemptCount] IS NULL OR [PartAttemptCount] >= 1),
        CONSTRAINT [CK_CheckingQuestions_Confidence] CHECK ([Confidence] >= 0 AND [Confidence] <= 1),
        CONSTRAINT [CK_CheckingQuestions_Marks] CHECK ([Marks] >= 0),
        CONSTRAINT [FK_CheckingQuestions_CheckingQuestionPapers_CheckingQuestionPaperId] FOREIGN KEY ([CheckingQuestionPaperId]) REFERENCES [CheckingQuestionPapers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE TABLE [StudentAnswerSubmissions] (
        [Id] int NOT NULL IDENTITY,
        [Number] nvarchar(20) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [FrontPageScanId] int NOT NULL,
        [RollNumber] nvarchar(20) NOT NULL,
        [SubjectCode] nvarchar(30) NOT NULL,
        [SubjectName] nvarchar(150) NULL,
        [ExaminationName] nvarchar(150) NULL,
        [PaperType] nvarchar(5) NULL,
        [QuestionPaperId] int NULL,
        [SentAt] datetime2(3) NULL,
        [SentBy] int NULL,
        [Runs] int NOT NULL,
        [AiEngine] nvarchar(100) NULL,
        [AiError] nvarchar(500) NULL,
        [EvaluatedAt] datetime2(3) NULL,
        [InputTokens] bigint NOT NULL,
        [OutputTokens] bigint NOT NULL,
        [SubmittedAt] datetime2(3) NULL,
        [SubmittedBy] int NULL,
        [ApprovedAt] datetime2(3) NULL,
        [ApprovedBy] int NULL,
        [FinalMarks] decimal(7,2) NULL,
        [MaximumMarks] decimal(7,2) NULL,
        [CancelledAt] datetime2(3) NULL,
        [CancelledBy] int NULL,
        [CancelReason] nvarchar(500) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        [CreatedBy] int NULL,
        [UpdatedAt] datetime2(3) NULL,
        [UpdatedBy] int NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_StudentAnswerSubmissions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_StudentAnswerSubmissions_Approved] CHECK ([Status] <> 'Approved' OR ([ApprovedAt] IS NOT NULL AND [ApprovedBy] IS NOT NULL AND [FinalMarks] IS NOT NULL AND [QuestionPaperId] IS NOT NULL)),
        CONSTRAINT [CK_StudentAnswerSubmissions_Approver] CHECK ([ApprovedBy] IS NULL OR ([ApprovedBy] <> [CreatedBy] AND [ApprovedBy] <> ISNULL([SentBy], 0) AND [ApprovedBy] <> ISNULL([SubmittedBy], 0))),
        CONSTRAINT [CK_StudentAnswerSubmissions_Cancelled] CHECK ([Status] <> 'Cancelled' OR [CancelledAt] IS NOT NULL),
        CONSTRAINT [FK_StudentAnswerSubmissions_CheckingQuestionPapers_QuestionPaperId] FOREIGN KEY ([QuestionPaperId]) REFERENCES [CheckingQuestionPapers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentAnswerSubmissions_FrontPageScans_FrontPageScanId] FOREIGN KEY ([FrontPageScanId]) REFERENCES [FrontPageScans] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentAnswerSubmissions_Users_ApprovedBy] FOREIGN KEY ([ApprovedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentAnswerSubmissions_Users_CancelledBy] FOREIGN KEY ([CancelledBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentAnswerSubmissions_Users_CreatedBy] FOREIGN KEY ([CreatedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentAnswerSubmissions_Users_SentBy] FOREIGN KEY ([SentBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StudentAnswerSubmissions_Users_SubmittedBy] FOREIGN KEY ([SubmittedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE TABLE [SubmissionAiMarks] (
        [Id] int NOT NULL IDENTITY,
        [SubmissionId] int NOT NULL,
        [Run] int NOT NULL,
        [QuestionId] int NOT NULL,
        [Answered] bit NOT NULL,
        [Marks] decimal(6,2) NOT NULL,
        [MaximumMarks] decimal(6,2) NOT NULL,
        [Transcript] nvarchar(max) NULL,
        [Pages] nvarchar(100) NULL,
        [ReadingConfidence] float NOT NULL,
        [MarkingConfidence] float NOT NULL,
        [Reasoning] nvarchar(2000) NULL,
        [Feedback] nvarchar(2000) NULL,
        [ReviewReason] nvarchar(1000) NULL,
        [CreatedAt] datetime2(3) NOT NULL,
        CONSTRAINT [PK_SubmissionAiMarks] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SubmissionAiMarks_Marks] CHECK ([Marks] >= 0 AND [Marks] <= [MaximumMarks]),
        CONSTRAINT [FK_SubmissionAiMarks_CheckingQuestions_QuestionId] FOREIGN KEY ([QuestionId]) REFERENCES [CheckingQuestions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SubmissionAiMarks_StudentAnswerSubmissions_SubmissionId] FOREIGN KEY ([SubmissionId]) REFERENCES [StudentAnswerSubmissions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE TABLE [SubmissionCheckedMarks] (
        [Id] int NOT NULL IDENTITY,
        [SubmissionId] int NOT NULL,
        [QuestionId] int NOT NULL,
        [Marks] decimal(6,2) NOT NULL,
        [Reason] nvarchar(500) NULL,
        [CheckedAt] datetime2(3) NOT NULL,
        [CheckedBy] int NOT NULL,
        CONSTRAINT [PK_SubmissionCheckedMarks] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SubmissionCheckedMarks_Marks] CHECK ([Marks] >= 0),
        CONSTRAINT [FK_SubmissionCheckedMarks_CheckingQuestions_QuestionId] FOREIGN KEY ([QuestionId]) REFERENCES [CheckingQuestions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SubmissionCheckedMarks_StudentAnswerSubmissions_SubmissionId] FOREIGN KEY ([SubmissionId]) REFERENCES [StudentAnswerSubmissions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SubmissionCheckedMarks_Users_CheckedBy] FOREIGN KEY ([CheckedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE TABLE [SubmissionDecisions] (
        [Id] int NOT NULL IDENTITY,
        [SubmissionId] int NOT NULL,
        [Decision] nvarchar(30) NOT NULL,
        [Reason] nvarchar(500) NULL,
        [Marks] decimal(7,2) NULL,
        [DecidedAt] datetime2(3) NOT NULL,
        [DecidedBy] int NOT NULL,
        CONSTRAINT [PK_SubmissionDecisions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SubmissionDecisions_Reason] CHECK ([Decision] = 'Approved' OR [Reason] IS NOT NULL),
        CONSTRAINT [FK_SubmissionDecisions_StudentAnswerSubmissions_SubmissionId] FOREIGN KEY ([SubmissionId]) REFERENCES [StudentAnswerSubmissions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SubmissionDecisions_Users_DecidedBy] FOREIGN KEY ([DecidedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE TABLE [SubmissionPages] (
        [Id] int NOT NULL IDENTITY,
        [SubmissionId] int NOT NULL,
        [PageNumber] int NOT NULL,
        [FileName] nvarchar(200) NOT NULL,
        [FilePage] int NOT NULL,
        [StorageKey] nvarchar(100) NOT NULL,
        [ThumbnailKey] nvarchar(100) NOT NULL,
        [Sha256] char(64) NOT NULL,
        [UploadedAt] datetime2(3) NOT NULL,
        [UploadedBy] int NOT NULL,
        CONSTRAINT [PK_SubmissionPages] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SubmissionPages_Number] CHECK ([PageNumber] >= 2 OR [PageNumber] < 0),
        CONSTRAINT [FK_SubmissionPages_StudentAnswerSubmissions_SubmissionId] FOREIGN KEY ([SubmissionId]) REFERENCES [StudentAnswerSubmissions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_SubmissionPages_Users_UploadedBy] FOREIGN KEY ([UploadedBy]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] ON;
    EXEC(N'INSERT INTO [Permissions] ([Id], [Code], [Description], [Module], [Name])
    VALUES (49, N''Checking.View'', N''See answer books started from a front page, their question paper, pages and marks.'', N''Answer checking'', N''View answer checking''),
    (50, N''Checking.Upload'', N''Start checking from a front page, upload the question paper and the answer pages, and send them to AI checking.'', N''Answer checking'', N''Upload and send to AI checking''),
    (51, N''Checking.Mark'', N''Check the AI''''s marks question by question, change a mark with a reason, and send the marks for approval.'', N''Answer checking'', N''Check AI marks'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'Description', N'Module', N'Name') AND [object_id] = OBJECT_ID(N'[Permissions]'))
        SET IDENTITY_INSERT [Permissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] ON;
    EXEC(N'INSERT INTO [RolePermissions] ([PermissionId], [RoleId])
    VALUES (49, 1),
    (50, 1),
    (51, 1),
    (49, 2),
    (50, 2),
    (51, 2)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PermissionId', N'RoleId') AND [object_id] = OBJECT_ID(N'[RolePermissions]'))
        SET IDENTITY_INSERT [RolePermissions] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_CheckingQuestionPapers_CreatedBy] ON [CheckingQuestionPapers] ([CreatedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_CheckingQuestionPapers_IsActive] ON [CheckingQuestionPapers] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_CheckingQuestionPapers_Number] ON [CheckingQuestionPapers] ([Number]) WHERE [Number] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_CheckingQuestionPapers_ReadyBy] ON [CheckingQuestionPapers] ([ReadyBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_CheckingQuestionPapers_ReplacedBy] ON [CheckingQuestionPapers] ([ReplacedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_CheckingQuestionPapers_SubjectCode_Status] ON [CheckingQuestionPapers] ([SubjectCode], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_CheckingQuestionPapers_Ready] ON [CheckingQuestionPapers] ([SubjectCode], [ExaminationName]) WHERE [Status] = ''Ready''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CheckingQuestions_CheckingQuestionPaperId_Sequence] ON [CheckingQuestions] ([CheckingQuestionPaperId], [Sequence]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_StudentAnswerSubmissions_ApprovedBy] ON [StudentAnswerSubmissions] ([ApprovedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_StudentAnswerSubmissions_CancelledBy] ON [StudentAnswerSubmissions] ([CancelledBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_StudentAnswerSubmissions_CreatedBy] ON [StudentAnswerSubmissions] ([CreatedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_StudentAnswerSubmissions_IsActive] ON [StudentAnswerSubmissions] ([IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StudentAnswerSubmissions_Number] ON [StudentAnswerSubmissions] ([Number]) WHERE [Number] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_StudentAnswerSubmissions_QuestionPaperId] ON [StudentAnswerSubmissions] ([QuestionPaperId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_StudentAnswerSubmissions_RollNumber_SubjectCode] ON [StudentAnswerSubmissions] ([RollNumber], [SubjectCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_StudentAnswerSubmissions_SentBy] ON [StudentAnswerSubmissions] ([SentBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_StudentAnswerSubmissions_Status_CreatedAt] ON [StudentAnswerSubmissions] ([Status], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_StudentAnswerSubmissions_SubmittedBy] ON [StudentAnswerSubmissions] ([SubmittedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_StudentAnswerSubmissions_FrontPage] ON [StudentAnswerSubmissions] ([FrontPageScanId]) WHERE [Status] <> ''Cancelled''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_SubmissionAiMarks_QuestionId] ON [SubmissionAiMarks] ([QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SubmissionAiMarks_SubmissionId_Run_QuestionId] ON [SubmissionAiMarks] ([SubmissionId], [Run], [QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_SubmissionCheckedMarks_CheckedBy] ON [SubmissionCheckedMarks] ([CheckedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_SubmissionCheckedMarks_QuestionId] ON [SubmissionCheckedMarks] ([QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SubmissionCheckedMarks_SubmissionId_QuestionId] ON [SubmissionCheckedMarks] ([SubmissionId], [QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_SubmissionDecisions_DecidedBy] ON [SubmissionDecisions] ([DecidedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_SubmissionDecisions_SubmissionId] ON [SubmissionDecisions] ([SubmissionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SubmissionPages_SubmissionId_PageNumber] ON [SubmissionPages] ([SubmissionId], [PageNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    CREATE INDEX [IX_SubmissionPages_UploadedBy] ON [SubmissionPages] ([UploadedBy]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    INSERT INTO [UserPermissions] ([UserId], [PermissionId], [GrantedAt], [GrantedBy])
    SELECT ur.[UserId], p.[Id], SYSUTCDATETIME(), NULL
    FROM [UserRoles] ur
    JOIN [Users] u ON u.[Id] = ur.[UserId]
    CROSS JOIN (VALUES (49), (50), (51)) p([Id])
    WHERE ur.[RoleId] = 2 AND u.[DeletedAt] IS NULL
      AND NOT EXISTS (SELECT 1 FROM [UserPermissions] x WHERE x.[UserId] = ur.[UserId] AND x.[PermissionId] = p.[Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_CheckingQuestionPapers_Locked] ON [dbo].[CheckingQuestionPapers] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF EXISTS (SELECT 1 FROM deleted WHERE [Status] = ''Replaced'')
            THROW 51000, ''A replaced question paper cannot be changed or deleted.'', 1;
        IF EXISTS (SELECT 1 FROM deleted d LEFT JOIN inserted i ON i.[Id] = d.[Id] WHERE d.[Status] = ''Ready'' AND (i.[Id] IS NULL OR i.[Status] <> ''Replaced''
            OR i.[SubjectCode] <> d.[SubjectCode] OR ISNULL(i.[ExaminationName], N'''') <> ISNULL(d.[ExaminationName], N'''') OR i.[StorageKey] <> d.[StorageKey]
            OR ISNULL(i.[Instructions], N'''') <> ISNULL(d.[Instructions], N'''') OR i.[Version] <> d.[Version] OR i.[ReadyBy] <> d.[ReadyBy]))
            THROW 51000, ''A confirmed question paper cannot be changed or deleted; it can only be replaced.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_CheckingQuestions_Locked] ON [dbo].[CheckingQuestions] AFTER INSERT, UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF EXISTS (SELECT 1 FROM (SELECT [CheckingQuestionPaperId] FROM inserted UNION SELECT [CheckingQuestionPaperId] FROM deleted) q
            JOIN [dbo].[CheckingQuestionPapers] p ON p.[Id] = q.[CheckingQuestionPaperId] WHERE p.[Status] IN (''Ready'', ''Replaced''))
            THROW 51000, ''The questions of a confirmed question paper cannot be changed.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_StudentAnswerSubmissions_Approved] ON [dbo].[StudentAnswerSubmissions] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF EXISTS (SELECT 1 FROM deleted WHERE [Status] = ''Approved'')
            THROW 51000, ''The marks of this answer book are approved and final.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_SubmissionPages_Locked] ON [dbo].[SubmissionPages] AFTER INSERT, UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF EXISTS (SELECT 1 FROM (SELECT [SubmissionId] FROM inserted UNION SELECT [SubmissionId] FROM deleted) x
            JOIN [dbo].[StudentAnswerSubmissions] s ON s.[Id] = x.[SubmissionId] WHERE s.[Status] NOT IN (''Draft'', ''AiFailed''))
            THROW 51000, ''The pages of an answer book sent to AI checking cannot be changed.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_SubmissionAiMarks_Immutable] ON [dbo].[SubmissionAiMarks] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        THROW 51000, ''AI recommendations are kept as they were given and cannot be changed or deleted.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_SubmissionCheckedMarks_Locked] ON [dbo].[SubmissionCheckedMarks] AFTER INSERT, UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF EXISTS (SELECT 1 FROM (SELECT [SubmissionId] FROM inserted UNION SELECT [SubmissionId] FROM deleted) x
            JOIN [dbo].[StudentAnswerSubmissions] s ON s.[Id] = x.[SubmissionId] WHERE s.[Status] = ''Approved'')
            THROW 51000, ''The marks of this answer book are approved and final.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    EXEC(N'CREATE TRIGGER [dbo].[TR_SubmissionDecisions_Immutable] ON [dbo].[SubmissionDecisions] AFTER UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        IF NOT EXISTS (SELECT 1 FROM deleted) RETURN;
        THROW 51000, ''Approval decisions cannot be changed or deleted.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230112332_AnswerCheckingWorkflow'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261230112332_AnswerCheckingWorkflow', N'10.0.16');
END;

COMMIT;
GO

