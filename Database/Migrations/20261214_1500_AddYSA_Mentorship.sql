/*
Migration: 20261214_1500_AddYSA_Mentorship
Author: Andres Sosa (with Claude)
Date: 2026-12-14
Description: The Missionary Mentorship Program (Programa de Mentoría Misional, PMM). Returned missionaries (RMs) mentor
  potential missionaries (PMs); external managers (EMs) from Llamados a Servir mentor the RMs and their PMs.
  YSA.MentorshipPeople   - who is in the program and how they are paired. Kind mentor (an RM), pm (a potential
                           missionary) or manager (an EM, usually not a ward member). A PM points at their mentor
                           (MentorId, same gender: the API checks it); a mentor points at the EM over their group
                           (ManagerId). Email is the address the person signs in with to the PMM app. A PM who is a
                           member is linked to their row on the future missionaries board (MissionaryCandidateId).
                           Proxy prefix YSMP.
  YSA.MentorshipGoals    - goals for a PM (set with their mentor or EM) or for a mentor (set with their EM): title,
                           category, details, target date, status active, done or dropped. Proxy prefix YSMG.
  YSA.MentorshipCheckIns - dated notes on a goal (how it went this week), by the PM, the mentor or the EM. Proxy YSMK.
  YSA.MentorshipPosts    - thoughts, scriptures, videos and pictures shared with a mentor's group (the mentor and
                           their PMs), kept in the app and shared to the group's WhatsApp by the share button.
                           PhotoId: an optional picture in YSA.Photos. Proxy prefix YSMS.
  YSA.AppUsers.CanSeeMentorship - the ward mission leader: sees the Mentoría tab in the bishopric app (read only).
Dependencies:
  20261130_1600_CreateYSA_Schema (schema YSA, YSA.Members, YSA.Photos, YSA.AppUsers)
  20261130_1610_AddYSA_Boards (YSA.MissionaryCandidates)
Rollback:
  DROP TABLE [YSA].[MentorshipCheckIns];
  DROP TABLE [YSA].[MentorshipGoals];
  DROP TABLE [YSA].[MentorshipPosts];
  DROP TABLE [YSA].[MentorshipPeople];
  ALTER TABLE [YSA].[AppUsers] DROP CONSTRAINT [DF_AppUsers_CanSeeMentorship];
  ALTER TABLE [YSA].[AppUsers] DROP COLUMN [CanSeeMentorship];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261214_1500_AddYSA_Mentorship';
Expected impact: four new empty tables and one new column on YSA.AppUsers (0 for everyone). No existing data changes.
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
SET XACT_ABORT ON;
BEGIN TRANSACTION;
BEGIN TRY
    DECLARE @MigrationName NVARCHAR(255) = N'20261214_1500_AddYSA_Mentorship';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.Members', N'U') IS NULL OR OBJECT_ID(N'YSA.Photos', N'U') IS NULL OR OBJECT_ID(N'YSA.AppUsers', N'U') IS NULL
        THROW 50001, 'The mentorship program needs YSA.Members, YSA.Photos and YSA.AppUsers (20261130_1600_CreateYSA_Schema).', 1;
    IF OBJECT_ID(N'YSA.MissionaryCandidates', N'U') IS NULL
        THROW 50002, 'The mentorship program needs YSA.MissionaryCandidates (20261130_1610_AddYSA_Boards).', 1;

    IF COL_LENGTH(N'YSA.AppUsers', N'CanSeeMentorship') IS NULL
    BEGIN
        ALTER TABLE [YSA].[AppUsers] ADD [CanSeeMentorship] [bit] NOT NULL
            CONSTRAINT [DF_AppUsers_CanSeeMentorship] DEFAULT ((0));
        PRINT 'Added [YSA].[AppUsers].[CanSeeMentorship]';
    END;

    IF OBJECT_ID(N'YSA.MentorshipPeople', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[MentorshipPeople]
        (
            [MentorshipPersonID] [int] IDENTITY(1,1) NOT NULL,
            -- The ward member, when they are one (EMs usually are not).
            [MemberId] [int] NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            -- mentor (a returned missionary), pm (a potential missionary) or manager (an external manager from Llamados a Servir).
            [Kind] [varchar](10) NOT NULL,
            -- The name when there is no member (or to show instead of the roster's).
            [PersonName] [nvarchar](200) NULL,
            -- Lower case. The address they sign in with to the PMM app; NULL: they can not sign in yet.
            [Email] [nvarchar](254) NULL,
            [Phone] [nvarchar](40) NULL,
            -- M or F. Mentors and their PMs are always the same gender.
            [Gender] [char](1) NULL,
            -- For a pm: their mentor (YSA.MentorshipPeople, Kind mentor).
            [MentorId] [int] NULL,
            -- For a mentor: the external manager over their group (YSA.MentorshipPeople, Kind manager).
            [ManagerId] [int] NULL,
            -- For a pm who is a member: their row on the future missionaries board.
            [MissionaryCandidateId] [int] NULL,
            [StartDate] [date] NULL,
            -- The bishopric's notes about the person in the program (only the bishopric and the mission leader read them).
            [Notes] [nvarchar](2000) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MentorshipPeople_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MentorshipPeople_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPeople_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipPeople_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPeople_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipPeople_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPeople_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_MentorshipPeople] PRIMARY KEY CLUSTERED ([MentorshipPersonID] ASC),
            CONSTRAINT [FK_MentorshipPeople_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
            CONSTRAINT [FK_MentorshipPeople_Mentor] FOREIGN KEY ([MentorId]) REFERENCES [YSA].[MentorshipPeople] ([MentorshipPersonID]),
            CONSTRAINT [FK_MentorshipPeople_Manager] FOREIGN KEY ([ManagerId]) REFERENCES [YSA].[MentorshipPeople] ([MentorshipPersonID]),
            CONSTRAINT [FK_MentorshipPeople_MissionaryCandidate] FOREIGN KEY ([MissionaryCandidateId]) REFERENCES [YSA].[MissionaryCandidates] ([MissionaryCandidateID]),
            CONSTRAINT [UQ_MentorshipPeople_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_MentorshipPeople_Kind] CHECK ([Kind] IN ('mentor', 'pm', 'manager')),
            CONSTRAINT [CK_MentorshipPeople_Person] CHECK ([MemberId] IS NOT NULL OR [PersonName] IS NOT NULL),
            CONSTRAINT [CK_MentorshipPeople_Gender] CHECK ([Gender] IS NULL OR [Gender] IN ('M', 'F')),
            CONSTRAINT [CK_MentorshipPeople_Email] CHECK ([Email] IS NULL OR [Email] LIKE N'%_@_%'),
            CONSTRAINT [CK_MentorshipPeople_MentorOnlyPm] CHECK ([MentorId] IS NULL OR [Kind] = 'pm'),
            CONSTRAINT [CK_MentorshipPeople_ManagerOnlyMentor] CHECK ([ManagerId] IS NULL OR [Kind] = 'mentor')
        );
        PRINT 'Created [YSA].[MentorshipPeople]';
    END;

    -- One active person per sign-in email: the PMM app finds who you are by it.
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MentorshipPeople') AND [name] = N'UX_MentorshipPeople_Email')
        CREATE UNIQUE NONCLUSTERED INDEX [UX_MentorshipPeople_Email] ON [YSA].[MentorshipPeople] ([Email])
            WHERE [IsActive] = 1 AND [Email] IS NOT NULL;
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MentorshipPeople') AND [name] = N'IX_MentorshipPeople_MentorId')
        CREATE NONCLUSTERED INDEX [IX_MentorshipPeople_MentorId] ON [YSA].[MentorshipPeople] ([MentorId]) WHERE [MentorId] IS NOT NULL;
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MentorshipPeople') AND [name] = N'IX_MentorshipPeople_ManagerId')
        CREATE NONCLUSTERED INDEX [IX_MentorshipPeople_ManagerId] ON [YSA].[MentorshipPeople] ([ManagerId]) WHERE [ManagerId] IS NOT NULL;

    IF OBJECT_ID(N'YSA.MentorshipGoals', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[MentorshipGoals]
        (
            [MentorshipGoalID] [int] IDENTITY(1,1) NOT NULL,
            -- Whose goal it is: a pm, or a mentor (goals their EM set with them).
            [PersonId] [int] NOT NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            [Title] [nvarchar](200) NOT NULL,
            -- scripture, pmg (Predicad Mi Evangelio), prayer, temple, church, health, papers, service, other.
            [Category] [varchar](10) NOT NULL CONSTRAINT [DF_MentorshipGoals_Category] DEFAULT ('other'),
            [Details] [nvarchar](2000) NULL,
            [TargetDate] [date] NULL,
            -- active, done or dropped.
            [Status] [varchar](8) NOT NULL CONSTRAINT [DF_MentorshipGoals_Status] DEFAULT ('active'),
            [DoneDate] [date] NULL,
            -- Email of who set it.
            [SetBy] [nvarchar](254) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MentorshipGoals_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MentorshipGoals_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipGoals_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipGoals_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipGoals_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipGoals_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipGoals_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_MentorshipGoals] PRIMARY KEY CLUSTERED ([MentorshipGoalID] ASC),
            CONSTRAINT [FK_MentorshipGoals_Person] FOREIGN KEY ([PersonId]) REFERENCES [YSA].[MentorshipPeople] ([MentorshipPersonID]),
            CONSTRAINT [UQ_MentorshipGoals_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_MentorshipGoals_Category] CHECK ([Category] IN ('scripture', 'pmg', 'prayer', 'temple', 'church', 'health', 'papers', 'service', 'other')),
            CONSTRAINT [CK_MentorshipGoals_Status] CHECK ([Status] IN ('active', 'done', 'dropped'))
        );
        PRINT 'Created [YSA].[MentorshipGoals]';
    END;
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MentorshipGoals') AND [name] = N'IX_MentorshipGoals_PersonId')
        CREATE NONCLUSTERED INDEX [IX_MentorshipGoals_PersonId] ON [YSA].[MentorshipGoals] ([PersonId]) WHERE [IsActive] = 1;

    IF OBJECT_ID(N'YSA.MentorshipCheckIns', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[MentorshipCheckIns]
        (
            [MentorshipCheckInID] [int] IDENTITY(1,1) NOT NULL,
            [GoalId] [int] NOT NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            [CheckInDate] [date] NOT NULL,
            [Note] [nvarchar](1000) NOT NULL,
            -- Who wrote it: email and the name shown.
            [AuthorEmail] [nvarchar](254) NULL,
            [AuthorName] [nvarchar](200) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MentorshipCheckIns_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MentorshipCheckIns_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipCheckIns_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipCheckIns_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipCheckIns_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipCheckIns_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipCheckIns_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_MentorshipCheckIns] PRIMARY KEY CLUSTERED ([MentorshipCheckInID] ASC),
            CONSTRAINT [FK_MentorshipCheckIns_Goal] FOREIGN KEY ([GoalId]) REFERENCES [YSA].[MentorshipGoals] ([MentorshipGoalID]),
            CONSTRAINT [UQ_MentorshipCheckIns_Proxy] UNIQUE ([Proxy])
        );
        PRINT 'Created [YSA].[MentorshipCheckIns]';
    END;
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MentorshipCheckIns') AND [name] = N'IX_MentorshipCheckIns_GoalId')
        CREATE NONCLUSTERED INDEX [IX_MentorshipCheckIns_GoalId] ON [YSA].[MentorshipCheckIns] ([GoalId], [CheckInDate]) WHERE [IsActive] = 1;

    IF OBJECT_ID(N'YSA.MentorshipPosts', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[MentorshipPosts]
        (
            [MentorshipPostID] [int] IDENTITY(1,1) NOT NULL,
            -- The group it is shared with: the mentor (Kind mentor) and their PMs.
            [GroupMentorId] [int] NOT NULL,
            -- An optional picture (YSA.Photos).
            [PhotoId] [int] NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            -- thought, scripture, video or picture.
            [Kind] [varchar](10) NOT NULL CONSTRAINT [DF_MentorshipPosts_Kind] DEFAULT ('thought'),
            [Title] [nvarchar](200) NULL,
            [Body] [nvarchar](4000) NULL,
            -- For a scripture: the reference (Alma 26:22).
            [ScriptureRef] [nvarchar](100) NULL,
            -- For a video or any link: an https address.
            [LinkUrl] [nvarchar](500) NULL,
            [AuthorEmail] [nvarchar](254) NULL,
            [AuthorName] [nvarchar](200) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MentorshipPosts_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MentorshipPosts_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPosts_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipPosts_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPosts_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipPosts_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPosts_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_MentorshipPosts] PRIMARY KEY CLUSTERED ([MentorshipPostID] ASC),
            CONSTRAINT [FK_MentorshipPosts_GroupMentor] FOREIGN KEY ([GroupMentorId]) REFERENCES [YSA].[MentorshipPeople] ([MentorshipPersonID]),
            CONSTRAINT [FK_MentorshipPosts_Photo] FOREIGN KEY ([PhotoId]) REFERENCES [YSA].[Photos] ([PhotoID]),
            CONSTRAINT [UQ_MentorshipPosts_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_MentorshipPosts_Kind] CHECK ([Kind] IN ('thought', 'scripture', 'video', 'picture')),
            CONSTRAINT [CK_MentorshipPosts_Content] CHECK ([Body] IS NOT NULL OR [LinkUrl] IS NOT NULL OR [PhotoId] IS NOT NULL OR [ScriptureRef] IS NOT NULL)
        );
        PRINT 'Created [YSA].[MentorshipPosts]';
    END;
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MentorshipPosts') AND [name] = N'IX_MentorshipPosts_GroupMentorId')
        CREATE NONCLUSTERED INDEX [IX_MentorshipPosts_GroupMentorId] ON [YSA].[MentorshipPosts] ([GroupMentorId], [CreatedDate]) WHERE [IsActive] = 1;
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MentorshipPosts') AND [name] = N'IX_MentorshipPosts_PhotoId')
        CREATE NONCLUSTERED INDEX [IX_MentorshipPosts_PhotoId] ON [YSA].[MentorshipPosts] ([PhotoId]) WHERE [PhotoId] IS NOT NULL;

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add the Missionary Mentorship Program (YSA.Mentorship*) and YSA.AppUsers.CanSeeMentorship', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
