/*
Migration: 20261213_2100_AddYSA_CalendarEvents
Author: Andres Sosa (with Claude)
Date: 2026-12-13
Description: The ward calendar. Leaders propose activities; the bishopric approves or declines each one.
  YSA.CalendarEvents - one row per occurrence: title, the activity (Description), who organizes it, where, the date
                       and an optional start and end time (no start time: all day). Status proposed, approved or
                       declined, with the bishopric's note, who decided and when. Proxy prefix YSCE.
                       A recurring event (family home evening every Monday, the temple trip every third Saturday) is
                       one row per occurrence sharing a SeriesKey, so each occurrence keeps its own activity and is
                       approved on its own (or all at once). Recurrence says how the series was made: weekly,
                       biweekly or monthly (the same weekday of the month: first, second, third, fourth or last).
                       FlyerPhotoId: an optional flyer image, kept in YSA.Photos like member photos, to share by
                       WhatsApp. The occurrences of a series may share one flyer.
Dependencies:
  20261130_1600_CreateYSA_Schema (schema YSA, YSA.Photos)
Rollback:
  DROP TABLE [YSA].[CalendarEvents];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261213_2100_AddYSA_CalendarEvents';
Expected impact: one new empty table (with a foreign key to YSA.Photos). No existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261213_2100_AddYSA_CalendarEvents';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.Photos', N'U') IS NULL
        THROW 50001, 'The ward calendar needs YSA.Photos (20261130_1600_CreateYSA_Schema).', 1;

    IF OBJECT_ID(N'YSA.CalendarEvents', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[CalendarEvents]
        (
            [CalendarEventID] [int] IDENTITY(1,1) NOT NULL,
            -- The flyer (YSA.Photos); NULL: none.
            [FlyerPhotoId] [int] NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            -- The occurrences of a recurring event share it; NULL for a one-time event.
            [SeriesKey] [uniqueidentifier] NULL,
            -- How the series was made: weekly, biweekly, monthly (the same weekday of the month). NULL: one time.
            [Recurrence] [varchar](10) NULL,
            [Title] [nvarchar](200) NOT NULL,
            -- The activity of this occurrence (plain text with line breaks and links).
            [Description] [nvarchar](4000) NULL,
            -- Who organizes it (Cuórum de élderes, Sociedad de Socorro, Actividades, ...).
            [Organizer] [nvarchar](150) NULL,
            [Location] [nvarchar](200) NULL,
            [EventDate] [date] NOT NULL,
            -- NULL: all day.
            [StartTime] [time](0) NULL,
            [EndTime] [time](0) NULL,
            -- proposed (waits for the bishopric), approved, declined.
            [Status] [varchar](10) NOT NULL CONSTRAINT [DF_CalendarEvents_Status] DEFAULT ('proposed'),
            -- The bishopric's note when they approve or decline (why not, what to change).
            [DecisionNote] [nvarchar](1000) NULL,
            -- Emails: who proposed it, who approved or declined it, and when.
            [ProposedBy] [nvarchar](254) NULL,
            [DecidedBy] [nvarchar](254) NULL,
            [DecidedDate] [datetimeoffset](7) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_CalendarEvents_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_CalendarEvents_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_CalendarEvents_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_CalendarEvents_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_CalendarEvents_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_CalendarEvents_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_CalendarEvents_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_CalendarEvents] PRIMARY KEY CLUSTERED ([CalendarEventID] ASC),
            CONSTRAINT [FK_CalendarEvents_FlyerPhoto] FOREIGN KEY ([FlyerPhotoId]) REFERENCES [YSA].[Photos] ([PhotoID]),
            CONSTRAINT [UQ_CalendarEvents_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_CalendarEvents_Status] CHECK ([Status] IN ('proposed', 'approved', 'declined')),
            CONSTRAINT [CK_CalendarEvents_Recurrence] CHECK ([Recurrence] IS NULL OR [Recurrence] IN ('weekly', 'biweekly', 'monthly')),
            CONSTRAINT [CK_CalendarEvents_Series] CHECK (([SeriesKey] IS NULL AND [Recurrence] IS NULL) OR ([SeriesKey] IS NOT NULL AND [Recurrence] IS NOT NULL)),
            CONSTRAINT [CK_CalendarEvents_Times] CHECK ([EndTime] IS NULL OR ([StartTime] IS NOT NULL AND [EndTime] >= [StartTime]))
        );
        PRINT 'Created [YSA].[CalendarEvents]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.CalendarEvents') AND [name] = N'IX_CalendarEvents_EventDate')
        CREATE NONCLUSTERED INDEX [IX_CalendarEvents_EventDate] ON [YSA].[CalendarEvents] ([EventDate], [StartTime]) WHERE [IsActive] = 1;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.CalendarEvents') AND [name] = N'IX_CalendarEvents_SeriesKey')
        CREATE NONCLUSTERED INDEX [IX_CalendarEvents_SeriesKey] ON [YSA].[CalendarEvents] ([SeriesKey], [EventDate])
            WHERE [IsActive] = 1 AND [SeriesKey] IS NOT NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.CalendarEvents') AND [name] = N'IX_CalendarEvents_FlyerPhotoId')
        CREATE NONCLUSTERED INDEX [IX_CalendarEvents_FlyerPhotoId] ON [YSA].[CalendarEvents] ([FlyerPhotoId])
            WHERE [FlyerPhotoId] IS NOT NULL;

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add YSA.CalendarEvents (ward calendar with approvals and recurring events)', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
