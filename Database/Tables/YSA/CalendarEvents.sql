/*
Object Type: Table
Schema: YSA
Name: CalendarEvents
Description: The ward calendar. Leaders (Leader, Admin, SuperAdmin) propose activities; the bishopric (SuperAdmin)
  approves or declines each one. One row per occurrence: a recurring event is one row per date sharing a SeriesKey,
  so each occurrence has its own activity and its own approval. Members see approved events only. An optional
  flyer (YSA.Photos) is shared by WhatsApp from the page.
Dependencies: YSA.Photos
Author: Andres Sosa (with Claude)
Created: 2026-12-13 (20261213_2100_AddYSA_CalendarEvents)
Modified: 2026-12-13
*/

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
GO
CREATE NONCLUSTERED INDEX [IX_CalendarEvents_EventDate] ON [YSA].[CalendarEvents] ([EventDate], [StartTime]) WHERE [IsActive] = 1;
GO
CREATE NONCLUSTERED INDEX [IX_CalendarEvents_SeriesKey] ON [YSA].[CalendarEvents] ([SeriesKey], [EventDate]) WHERE [IsActive] = 1 AND [SeriesKey] IS NOT NULL;
GO
CREATE NONCLUSTERED INDEX [IX_CalendarEvents_FlyerPhotoId] ON [YSA].[CalendarEvents] ([FlyerPhotoId]) WHERE [FlyerPhotoId] IS NOT NULL;
GO
