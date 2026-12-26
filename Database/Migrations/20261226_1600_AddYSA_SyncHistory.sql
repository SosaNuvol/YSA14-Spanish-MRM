/*
Migration: 20261226_1600_AddYSA_SyncHistory
Author: Andres Sosa (with Claude)
Date: 2026-12-26
Description: The sync history: what each sync with LCR (or roster import) added, changed, released or deactivated.
  YSA.SyncRuns    - one row per sync: where it came from (Source: lcr-callings from the "Sincronizar con LCR" screen,
                    lcr-members from Import-LcrReports.ps1, roster from Import-Roster.ps1), who ran it (RunBy: the
                    signed-in email, or the Windows user for a script) and when (RunDate). Proxy prefix YSSR.
  YSA.SyncChanges - one row per change in a sync: Entity (member, calling, catalog), Action (added, updated, completed,
                    released, deactivated, catalog), the proxy (or catalog code) of the row it changed, a Label to show
                    (the person and the calling) and Details (which fields went from what to what). Child of a run;
                    no proxy of its own.
  Member data: only SuperAdmin and Admin read it (/api/sync-runs), like the members' contact details.
Dependencies:
  20261130_1600_CreateYSA_Schema (schema YSA)
Rollback:
  DROP TABLE [YSA].[SyncChanges];
  DROP TABLE [YSA].[SyncRuns];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261226_1600_AddYSA_SyncHistory';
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261226_1600_AddYSA_SyncHistory';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF SCHEMA_ID(N'YSA') IS NULL
        THROW 50001, 'The sync history needs the YSA schema (20261130_1600_CreateYSA_Schema).', 1;

    IF OBJECT_ID(N'YSA.SyncRuns', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[SyncRuns]
        (
            [SyncRunID] [int] IDENTITY(1,1) NOT NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            -- lcr-callings (the Sincronizar con LCR screen), lcr-members (Import-LcrReports.ps1), roster (Import-Roster.ps1).
            [Source] [varchar](20) NOT NULL,
            -- The signed-in email, or DOMAIN\user for a script.
            [RunBy] [nvarchar](254) NULL,
            [RunDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SyncRuns_RunDate] DEFAULT (SYSDATETIMEOFFSET()),
            -- Free text: the files a script loaded, how many rows LCR had, ...
            [Notes] [nvarchar](1000) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_SyncRuns_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_SyncRuns_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SyncRuns_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_SyncRuns_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SyncRuns_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_SyncRuns_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SyncRuns_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_SyncRuns] PRIMARY KEY CLUSTERED ([SyncRunID] ASC),
            CONSTRAINT [UQ_SyncRuns_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_SyncRuns_Source] CHECK ([Source] IN ('lcr-callings', 'lcr-members', 'roster'))
        );
        PRINT 'Created [YSA].[SyncRuns]';
    END;

    IF OBJECT_ID(N'YSA.SyncChanges', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[SyncChanges]
        (
            [SyncChangeID] [int] IDENTITY(1,1) NOT NULL,
            [SyncRunId] [int] NOT NULL,
            -- member, calling or catalog.
            [Entity] [varchar](10) NOT NULL,
            -- added, updated, completed (a board card marked done), released, deactivated, missing (an active member not in
            -- the file; left active), catalog (a catalog name changed).
            [Action] [varchar](12) NOT NULL,
            -- The proxy of the member or calling, or the catalog code, that changed.
            [TargetProxy] [varchar](100) NULL,
            -- What to show: the person, and the calling.
            [Label] [nvarchar](300) NOT NULL,
            -- Which fields changed, from what to what ("phone: (empty) -> 801...", "since: -> 2026-08-23").
            [Details] [nvarchar](2000) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_SyncChanges_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_SyncChanges_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SyncChanges_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_SyncChanges_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SyncChanges_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_SyncChanges_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SyncChanges_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_SyncChanges] PRIMARY KEY CLUSTERED ([SyncChangeID] ASC),
            CONSTRAINT [FK_SyncChanges_SyncRuns] FOREIGN KEY ([SyncRunId]) REFERENCES [YSA].[SyncRuns] ([SyncRunID]),
            CONSTRAINT [CK_SyncChanges_Entity] CHECK ([Entity] IN ('member', 'calling', 'catalog')),
            CONSTRAINT [CK_SyncChanges_Action] CHECK ([Action] IN ('added', 'updated', 'completed', 'released', 'deactivated', 'missing', 'catalog'))
        );
        PRINT 'Created [YSA].[SyncChanges]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.SyncRuns') AND [name] = N'IX_SyncRuns_RunDate')
        CREATE NONCLUSTERED INDEX [IX_SyncRuns_RunDate] ON [YSA].[SyncRuns] ([RunDate] DESC) WHERE [IsActive] = 1;
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.SyncChanges') AND [name] = N'IX_SyncChanges_SyncRunId')
        CREATE NONCLUSTERED INDEX [IX_SyncChanges_SyncRunId] ON [YSA].[SyncChanges] ([SyncRunId]) INCLUDE ([Action]);

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add YSA.SyncRuns and YSA.SyncChanges (the sync history)', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
