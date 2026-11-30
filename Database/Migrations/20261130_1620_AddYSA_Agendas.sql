/*
Migration: 20261130_1620_AddYSA_Agendas
Author: Andres Sosa (with Claude)
Date: 2026-11-30
Description: Adds meeting agendas:
  YSA.Agendas        - bishopric meeting and ward council agendas (root).
  YSA.AgendaItems    - topics, in order.
  YSA.AgendaActions  - assignments; open ones carry over to the next agenda.
Dependencies:
  20261130_1600_CreateYSA_Schema (YSA schema)
Rollback:
  DROP TABLE [YSA].[AgendaActions];
  DROP TABLE [YSA].[AgendaItems];
  DROP TABLE [YSA].[Agendas];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261130_1620_AddYSA_Agendas';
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261130_1620_AddYSA_Agendas';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF SCHEMA_ID(N'YSA') IS NULL
        THROW 50001, 'Agendas need the YSA schema (20261130_1600_CreateYSA_Schema).', 1;

    IF OBJECT_ID(N'YSA.Agendas', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[Agendas]
        (
            [AgendaID] [int] IDENTITY(1,1) NOT NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            -- bishopric (bishopric meeting) or council (ward council).
            [MeetingType] [varchar](10) NOT NULL,
            [MeetingDate] [date] NOT NULL,
            [Presiding] [nvarchar](150) NULL,
            [Conducting] [nvarchar](150) NULL,
            [Attending] [nvarchar](500) NULL,
            [OpeningPrayer] [nvarchar](150) NULL,
            [ClosingPrayer] [nvarchar](150) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_Agendas_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_Agendas_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Agendas_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Agendas_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Agendas_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Agendas_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Agendas_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_Agendas] PRIMARY KEY CLUSTERED ([AgendaID] ASC),
            CONSTRAINT [UQ_Agendas_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_Agendas_MeetingType] CHECK ([MeetingType] IN ('bishopric', 'council'))
        );
        PRINT 'Created [YSA].[Agendas]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Agendas') AND [name] = N'IX_Agendas_MeetingDate')
        CREATE NONCLUSTERED INDEX [IX_Agendas_MeetingDate] ON [YSA].[Agendas] ([MeetingDate] DESC) WHERE [IsActive] = 1;

    IF OBJECT_ID(N'YSA.AgendaItems', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[AgendaItems]
        (
            [AgendaItemID] [int] IDENTITY(1,1) NOT NULL,
            [AgendaId] [int] NOT NULL,
            [SortOrder] [int] NOT NULL,
            [Title] [nvarchar](300) NOT NULL,
            [Notes] [nvarchar](4000) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_AgendaItems_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_AgendaItems_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AgendaItems_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AgendaItems_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AgendaItems_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AgendaItems_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AgendaItems_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_AgendaItems] PRIMARY KEY CLUSTERED ([AgendaItemID] ASC),
            CONSTRAINT [FK_AgendaItems_Agendas] FOREIGN KEY ([AgendaId]) REFERENCES [YSA].[Agendas] ([AgendaID])
        );
        PRINT 'Created [YSA].[AgendaItems]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.AgendaItems') AND [name] = N'IX_AgendaItems_AgendaId')
        CREATE NONCLUSTERED INDEX [IX_AgendaItems_AgendaId] ON [YSA].[AgendaItems] ([AgendaId], [SortOrder]);

    IF OBJECT_ID(N'YSA.AgendaActions', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[AgendaActions]
        (
            [AgendaActionID] [int] IDENTITY(1,1) NOT NULL,
            [AgendaId] [int] NOT NULL,
            [SortOrder] [int] NOT NULL,
            [Task] [nvarchar](300) NOT NULL,
            [AssignedTo] [nvarchar](150) NULL,
            [IsDone] [bit] NOT NULL CONSTRAINT [DF_AgendaActions_IsDone] DEFAULT ((0)),
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_AgendaActions_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_AgendaActions_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AgendaActions_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AgendaActions_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AgendaActions_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AgendaActions_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AgendaActions_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_AgendaActions] PRIMARY KEY CLUSTERED ([AgendaActionID] ASC),
            CONSTRAINT [FK_AgendaActions_Agendas] FOREIGN KEY ([AgendaId]) REFERENCES [YSA].[Agendas] ([AgendaID])
        );
        PRINT 'Created [YSA].[AgendaActions]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.AgendaActions') AND [name] = N'IX_AgendaActions_AgendaId')
        CREATE NONCLUSTERED INDEX [IX_AgendaActions_AgendaId] ON [YSA].[AgendaActions] ([AgendaId], [SortOrder]);

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add YSA agendas: Agendas, AgendaItems, AgendaActions', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
