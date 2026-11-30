/*
Migration: 20261130_1610_AddYSA_Boards
Author: Andres Sosa (with Claude)
Date: 2026-11-30
Description: Adds the three boards:
  YSA.Callings              - callings and releases by stage (proposed .. setapart); done calls are the current callings.
  YSA.MissionaryCandidates  - future missionaries by stage (interested .. field).
  YSA.NewConverts           - new converts by stage (baptized .. endowed).
Dependencies:
  20261130_1600_CreateYSA_Schema (YSA.Members, YSA.Organizations)
Rollback:
  DROP TABLE [YSA].[NewConverts];
  DROP TABLE [YSA].[MissionaryCandidates];
  DROP TABLE [YSA].[Callings];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261130_1610_AddYSA_Boards';
Expected impact: three new empty tables. No existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261130_1610_AddYSA_Boards';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.Members', N'U') IS NULL OR OBJECT_ID(N'YSA.Organizations', N'U') IS NULL
        THROW 50001, 'The boards need YSA.Members and YSA.Organizations (20261130_1600_CreateYSA_Schema).', 1;

    IF OBJECT_ID(N'YSA.Callings', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[Callings]
        (
            [CallingID] [int] IDENTITY(1,1) NOT NULL,
            [MemberId] [int] NULL,
            [OrganizationId] [int] NOT NULL,
            -- For a release: the calling being released.
            [LinkedCallingId] [int] NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            -- Name to show when the person is not in YSA.Members.
            [PersonName] [nvarchar](200) NULL,
            [Position] [nvarchar](150) NOT NULL,
            -- call (extend a calling) or release.
            [Kind] [varchar](10) NOT NULL CONSTRAINT [DF_Callings_Kind] DEFAULT ('call'),
            -- proposed, approved (to extend), extended, accepted, sustained, setapart.
            [Stage] [varchar](10) NOT NULL CONSTRAINT [DF_Callings_Stage] DEFAULT ('proposed'),
            [ExtendedBy] [nvarchar](150) NULL,
            [TargetDate] [date] NULL,
            -- When the person started serving (set when a call is done).
            [SinceDate] [date] NULL,
            [IsDone] [bit] NOT NULL CONSTRAINT [DF_Callings_IsDone] DEFAULT ((0)),
            [DoneDate] [date] NULL,
            [IsReleased] [bit] NOT NULL CONSTRAINT [DF_Callings_IsReleased] DEFAULT ((0)),
            [ReleasedDate] [date] NULL,
            -- A release for this calling is in progress on the board.
            [IsReleasePending] [bit] NOT NULL CONSTRAINT [DF_Callings_IsReleasePending] DEFAULT ((0)),
            [Notes] [nvarchar](2000) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_Callings_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_Callings_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Callings_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Callings_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Callings_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Callings_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Callings_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_Callings] PRIMARY KEY CLUSTERED ([CallingID] ASC),
            CONSTRAINT [FK_Callings_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
            CONSTRAINT [FK_Callings_Organizations] FOREIGN KEY ([OrganizationId]) REFERENCES [YSA].[Organizations] ([OrganizationID]),
            CONSTRAINT [FK_Callings_Callings] FOREIGN KEY ([LinkedCallingId]) REFERENCES [YSA].[Callings] ([CallingID]),
            CONSTRAINT [UQ_Callings_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_Callings_Kind] CHECK ([Kind] IN ('call', 'release')),
            CONSTRAINT [CK_Callings_Stage] CHECK ([Stage] IN ('proposed', 'approved', 'extended', 'accepted', 'sustained', 'setapart')),
            CONSTRAINT [CK_Callings_LinkedCallingId] CHECK ([LinkedCallingId] IS NULL OR [Kind] = 'release'),
            CONSTRAINT [CK_Callings_Person] CHECK ([MemberId] IS NOT NULL OR [PersonName] IS NOT NULL)
        );
        PRINT 'Created [YSA].[Callings]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Callings') AND [name] = N'IX_Callings_MemberId')
        CREATE NONCLUSTERED INDEX [IX_Callings_MemberId] ON [YSA].[Callings] ([MemberId]) WHERE [MemberId] IS NOT NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Callings') AND [name] = N'IX_Callings_OrganizationId')
        CREATE NONCLUSTERED INDEX [IX_Callings_OrganizationId] ON [YSA].[Callings] ([OrganizationId]);

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Callings') AND [name] = N'IX_Callings_LinkedCallingId')
        CREATE NONCLUSTERED INDEX [IX_Callings_LinkedCallingId] ON [YSA].[Callings] ([LinkedCallingId]) WHERE [LinkedCallingId] IS NOT NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Callings') AND [name] = N'IX_Callings_Directory')
        CREATE NONCLUSTERED INDEX [IX_Callings_Directory] ON [YSA].[Callings] ([OrganizationId], [MemberId]) INCLUDE ([Position], [SinceDate], [PersonName]) WHERE [IsActive] = 1 AND [Kind] = 'call' AND [IsDone] = 1 AND [IsReleased] = 0;

    IF OBJECT_ID(N'YSA.MissionaryCandidates', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[MissionaryCandidates]
        (
            [MissionaryCandidateID] [int] IDENTITY(1,1) NOT NULL,
            [MemberId] [int] NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            [PersonName] [nvarchar](200) NULL,
            -- interested, preparing, papers (in progress), submitted, called, endowed, field.
            [Stage] [varchar](10) NOT NULL CONSTRAINT [DF_MissionaryCandidates_Stage] DEFAULT ('interested'),
            [Mission] [nvarchar](150) NULL,
            -- Who is helping them prepare.
            [Helper] [nvarchar](150) NULL,
            [TargetDate] [date] NULL,
            [IsDone] [bit] NOT NULL CONSTRAINT [DF_MissionaryCandidates_IsDone] DEFAULT ((0)),
            [DoneDate] [date] NULL,
            [Notes] [nvarchar](2000) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MissionaryCandidates_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MissionaryCandidates_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MissionaryCandidates_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MissionaryCandidates_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MissionaryCandidates_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MissionaryCandidates_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MissionaryCandidates_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_MissionaryCandidates] PRIMARY KEY CLUSTERED ([MissionaryCandidateID] ASC),
            CONSTRAINT [FK_MissionaryCandidates_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
            CONSTRAINT [UQ_MissionaryCandidates_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_MissionaryCandidates_Stage] CHECK ([Stage] IN ('interested', 'preparing', 'papers', 'submitted', 'called', 'endowed', 'field')),
            CONSTRAINT [CK_MissionaryCandidates_Person] CHECK ([MemberId] IS NOT NULL OR [PersonName] IS NOT NULL)
        );
        PRINT 'Created [YSA].[MissionaryCandidates]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MissionaryCandidates') AND [name] = N'IX_MissionaryCandidates_MemberId')
        CREATE NONCLUSTERED INDEX [IX_MissionaryCandidates_MemberId] ON [YSA].[MissionaryCandidates] ([MemberId]) WHERE [MemberId] IS NOT NULL;

    IF OBJECT_ID(N'YSA.NewConverts', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[NewConverts]
        (
            [NewConvertID] [int] IDENTITY(1,1) NOT NULL,
            [MemberId] [int] NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            [PersonName] [nvarchar](200) NULL,
            -- baptized, confirmed, aaronic, limited (limited-use recommend), serving, melch, prep (temple preparation), endowed.
            [Stage] [varchar](10) NOT NULL CONSTRAINT [DF_NewConverts_Stage] DEFAULT ('baptized'),
            [BaptismDate] [date] NULL,
            -- Ministering brothers/sisters assigned.
            [Ministers] [nvarchar](200) NULL,
            [IsDone] [bit] NOT NULL CONSTRAINT [DF_NewConverts_IsDone] DEFAULT ((0)),
            [DoneDate] [date] NULL,
            [Notes] [nvarchar](2000) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_NewConverts_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_NewConverts_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_NewConverts_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_NewConverts_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_NewConverts_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_NewConverts_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_NewConverts_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_NewConverts] PRIMARY KEY CLUSTERED ([NewConvertID] ASC),
            CONSTRAINT [FK_NewConverts_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
            CONSTRAINT [UQ_NewConverts_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_NewConverts_Stage] CHECK ([Stage] IN ('baptized', 'confirmed', 'aaronic', 'limited', 'serving', 'melch', 'prep', 'endowed')),
            CONSTRAINT [CK_NewConverts_Person] CHECK ([MemberId] IS NOT NULL OR [PersonName] IS NOT NULL)
        );
        PRINT 'Created [YSA].[NewConverts]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.NewConverts') AND [name] = N'IX_NewConverts_MemberId')
        CREATE NONCLUSTERED INDEX [IX_NewConverts_MemberId] ON [YSA].[NewConverts] ([MemberId]) WHERE [MemberId] IS NOT NULL;

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add YSA boards: Callings, MissionaryCandidates, NewConverts', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
