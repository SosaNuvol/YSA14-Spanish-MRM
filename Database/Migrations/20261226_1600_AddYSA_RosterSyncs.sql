/*
Migration: 20261226_1600_AddYSA_RosterSyncs
Author: Andres Sosa (with Claude)
Date: 2026-12-26
Description: The history of roster syncs: what each load of the roster (Import-Roster.ps1, Import-LcrReports.ps1)
  changed in YSA.Members, so the bishopric can see it in the app (the Sincronizaciones tab).
  YSA.RosterSyncs       - one row per sync that changed the database (never for -WhatIf): when, where the rows came
                          from (ROSTER, LCR), the report files' names, who ran it, and the counts (rows in the file,
                          added, updated, contacts filled, unchanged, active members not in the file). Proxy prefix YSRS.
  YSA.RosterSyncChanges - what changed, one row per member and field:
                            added    a new member;
                            updated  a field the roster owns changed (GivenNames, Surnames, Gender, Age): old and new;
                            filled   an empty field was filled (Phone, Email, PreferredName, BirthDate, Address): new;
                            missing  an active member who is not in the file (left active; the page can deactivate).
                          Old and new values can be contact data, birth date or address: the API gives them only to
                          admins, like the members themselves.
  Nothing is ever deleted by a sync, so there is no "deleted" change.
Dependencies:
  20261130_1600_CreateYSA_Schema (schema YSA, YSA.Members)
Rollback:
  DROP TABLE [YSA].[RosterSyncChanges];
  DROP TABLE [YSA].[RosterSyncs];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261226_1600_AddYSA_RosterSyncs';
Expected impact: two new empty tables. No existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261226_1600_AddYSA_RosterSyncs';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.Members', N'U') IS NULL
        THROW 50001, 'The roster sync history needs YSA.Members (20261130_1600_CreateYSA_Schema).', 1;

    IF OBJECT_ID(N'YSA.RosterSyncs', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[RosterSyncs]
        (
            [RosterSyncID] [int] IDENTITY(1,1) NOT NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            -- Where the rows came from: ROSTER (a roster JSON) or LCR (LCR custom reports).
            [Source] [varchar](20) NOT NULL,
            -- The report files' names (no folders), comma separated.
            [Files] [nvarchar](500) NULL,
            -- Who ran it (the Windows account of the script).
            [RunBy] [nvarchar](254) NULL,
            [RowsInFile] [int] NOT NULL,
            [Inserted] [int] NOT NULL,
            [Updated] [int] NOT NULL,
            [ContactsFilled] [int] NOT NULL,
            [Unchanged] [int] NOT NULL,
            [NotInFile] [int] NOT NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_RosterSyncs_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_RosterSyncs_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_RosterSyncs_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_RosterSyncs_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_RosterSyncs_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_RosterSyncs_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_RosterSyncs_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_RosterSyncs] PRIMARY KEY CLUSTERED ([RosterSyncID] ASC),
            CONSTRAINT [UQ_RosterSyncs_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_RosterSyncs_Counts] CHECK ([RowsInFile] >= 0 AND [Inserted] >= 0 AND [Updated] >= 0
                AND [ContactsFilled] >= 0 AND [Unchanged] >= 0 AND [NotInFile] >= 0)
        );
        PRINT 'Created [YSA].[RosterSyncs]';
    END;

    IF OBJECT_ID(N'YSA.RosterSyncChanges', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[RosterSyncChanges]
        (
            [RosterSyncChangeID] [int] IDENTITY(1,1) NOT NULL,
            [RosterSyncId] [int] NOT NULL,
            [MemberId] [int] NOT NULL,
            -- added, updated, filled or missing (see the migration's description).
            [ChangeType] [varchar](10) NOT NULL,
            -- updated: GivenNames, Surnames, Gender, Age. filled: Phone, Email, PreferredName, BirthDate, Address.
            [FieldName] [varchar](30) NULL,
            [OldValue] [nvarchar](800) NULL,
            [NewValue] [nvarchar](800) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_RosterSyncChanges_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_RosterSyncChanges_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_RosterSyncChanges_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_RosterSyncChanges_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_RosterSyncChanges_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_RosterSyncChanges_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_RosterSyncChanges_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_RosterSyncChanges] PRIMARY KEY CLUSTERED ([RosterSyncChangeID] ASC),
            CONSTRAINT [FK_RosterSyncChanges_RosterSyncs] FOREIGN KEY ([RosterSyncId]) REFERENCES [YSA].[RosterSyncs] ([RosterSyncID]),
            CONSTRAINT [FK_RosterSyncChanges_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
            CONSTRAINT [CK_RosterSyncChanges_ChangeType] CHECK ([ChangeType] IN ('added', 'updated', 'filled', 'missing'))
        );
        PRINT 'Created [YSA].[RosterSyncChanges]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.RosterSyncChanges') AND [name] = N'IX_RosterSyncChanges_RosterSyncId')
        CREATE NONCLUSTERED INDEX [IX_RosterSyncChanges_RosterSyncId] ON [YSA].[RosterSyncChanges] ([RosterSyncId], [ChangeType]);
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.RosterSyncChanges') AND [name] = N'IX_RosterSyncChanges_MemberId')
        CREATE NONCLUSTERED INDEX [IX_RosterSyncChanges_MemberId] ON [YSA].[RosterSyncChanges] ([MemberId]);

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add YSA.RosterSyncs and YSA.RosterSyncChanges (what each roster sync changed)', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
