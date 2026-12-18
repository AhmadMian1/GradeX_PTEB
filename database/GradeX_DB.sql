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

