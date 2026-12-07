/*
Migration: 20261207_2300_AddYSA_Appointments
Author: Andres Sosa (with Claude)
Date: 2026-12-07
Description: The bishop's appointment schedule (Citas tab), so the secretaries can book and keep his appointments.
  YSA.AppointmentReasons - why the member comes (catalog kept in the page, like the calling catalog). Seeded with
                           temple recommend interview, follow-up visit, counseling, tithing declaration, calling
                           interview and other. Addressed by Code; no proxy.
  YSA.AppointmentHours   - the usual weekly hours, one row per weekday. Seeded: Sunday 11:00-13:00, Tuesday and
                           Thursday 19:30-21:30. Addressed by weekday; no proxy.
  YSA.AppointmentDays    - a change on one date (other hours, an extra day, or closed). Addressed by date; no proxy.
  YSA.Appointments       - one row per appointment: member or name, date, start time, minutes, reason, status, notes.
                           Proxy prefix YSAP.
Dependencies:
  20261130_1600_CreateYSA_Schema (YSA.Members)
Rollback:
  DROP TABLE [YSA].[Appointments];
  DROP TABLE [YSA].[AppointmentDays];
  DROP TABLE [YSA].[AppointmentHours];
  DROP TABLE [YSA].[AppointmentReasons];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261207_2300_AddYSA_Appointments';
Expected impact: four new tables; AppointmentReasons gets 6 rows and AppointmentHours 3. No existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261207_2300_AddYSA_Appointments';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.Members', N'U') IS NULL
        THROW 50001, 'Appointments need YSA.Members (20261130_1600_CreateYSA_Schema).', 1;

    IF OBJECT_ID(N'YSA.AppointmentReasons', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[AppointmentReasons]
        (
            [AppointmentReasonID] [int] IDENTITY(1,1) NOT NULL,
            -- Stable key the page uses (readable for the seeded ones, generated for the ones added in the page).
            [Code] [varchar](40) NOT NULL,
            [NameEs] [nvarchar](150) NOT NULL,
            [NameEn] [nvarchar](150) NOT NULL,
            -- Order in the reason list.
            [SortOrder] [int] NOT NULL CONSTRAINT [DF_AppointmentReasons_SortOrder] DEFAULT ((0)),
            -- How long an appointment for this reason usually takes; the page proposes it as the length.
            [Minutes] [int] NOT NULL CONSTRAINT [DF_AppointmentReasons_Minutes] DEFAULT ((15)),
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_AppointmentReasons_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_AppointmentReasons_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentReasons_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AppointmentReasons_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentReasons_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AppointmentReasons_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentReasons_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_AppointmentReasons] PRIMARY KEY CLUSTERED ([AppointmentReasonID] ASC),
            CONSTRAINT [UQ_AppointmentReasons_Code] UNIQUE ([Code]),
            CONSTRAINT [CK_AppointmentReasons_Minutes] CHECK ([Minutes] BETWEEN 5 AND 240)
        );
        PRINT 'Created [YSA].[AppointmentReasons]';
    END;

    IF OBJECT_ID(N'YSA.AppointmentHours', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[AppointmentHours]
        (
            [AppointmentHourID] [int] IDENTITY(1,1) NOT NULL,
            -- 0 = Sunday ... 6 = Saturday (as JavaScript's getDay and .NET's DayOfWeek).
            [Weekday] [tinyint] NOT NULL,
            [StartTime] [time](0) NOT NULL,
            [EndTime] [time](0) NOT NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_AppointmentHours_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_AppointmentHours_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentHours_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AppointmentHours_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentHours_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AppointmentHours_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentHours_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_AppointmentHours] PRIMARY KEY CLUSTERED ([AppointmentHourID] ASC),
            CONSTRAINT [UQ_AppointmentHours_Weekday] UNIQUE ([Weekday]),
            CONSTRAINT [CK_AppointmentHours_Weekday] CHECK ([Weekday] BETWEEN 0 AND 6),
            CONSTRAINT [CK_AppointmentHours_Times] CHECK ([EndTime] > [StartTime])
        );
        PRINT 'Created [YSA].[AppointmentHours]';
    END;

    IF OBJECT_ID(N'YSA.AppointmentDays', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[AppointmentDays]
        (
            [AppointmentDayID] [int] IDENTITY(1,1) NOT NULL,
            [DayDate] [date] NOT NULL,
            -- The hours that day, instead of the weekly ones (for example 10:00 instead of 11:00). NULL when closed.
            [StartTime] [time](0) NULL,
            [EndTime] [time](0) NULL,
            -- The bishop does not see anyone that day (travel, stake conference...).
            [IsClosed] [bit] NOT NULL CONSTRAINT [DF_AppointmentDays_IsClosed] DEFAULT ((0)),
            [Notes] [nvarchar](500) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_AppointmentDays_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_AppointmentDays_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentDays_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AppointmentDays_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentDays_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AppointmentDays_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentDays_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_AppointmentDays] PRIMARY KEY CLUSTERED ([AppointmentDayID] ASC),
            CONSTRAINT [UQ_AppointmentDays_DayDate] UNIQUE ([DayDate]),
            CONSTRAINT [CK_AppointmentDays_Times] CHECK (([IsClosed] = 1 AND [StartTime] IS NULL AND [EndTime] IS NULL)
                OR ([IsClosed] = 0 AND [StartTime] IS NOT NULL AND [EndTime] IS NOT NULL AND [EndTime] > [StartTime]))
        );
        PRINT 'Created [YSA].[AppointmentDays]';
    END;

    IF OBJECT_ID(N'YSA.Appointments', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[Appointments]
        (
            [AppointmentID] [int] IDENTITY(1,1) NOT NULL,
            -- The member, or NULL for someone who is not on the roster (then PersonName).
            [MemberId] [int] NULL,
            [AppointmentReasonId] [int] NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            [PersonName] [nvarchar](200) NULL,
            [AppointmentDate] [date] NOT NULL,
            [StartTime] [time](0) NOT NULL,
            [Minutes] [int] NOT NULL CONSTRAINT [DF_Appointments_Minutes] DEFAULT ((15)),
            -- scheduled, done, noshow, cancelled.
            [Status] [varchar](10) NOT NULL CONSTRAINT [DF_Appointments_Status] DEFAULT ('scheduled'),
            [Notes] [nvarchar](2000) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_Appointments_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_Appointments_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Appointments_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Appointments_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Appointments_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Appointments_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Appointments_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_Appointments] PRIMARY KEY CLUSTERED ([AppointmentID] ASC),
            CONSTRAINT [FK_Appointments_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
            CONSTRAINT [FK_Appointments_AppointmentReasons] FOREIGN KEY ([AppointmentReasonId]) REFERENCES [YSA].[AppointmentReasons] ([AppointmentReasonID]),
            CONSTRAINT [UQ_Appointments_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_Appointments_Status] CHECK ([Status] IN ('scheduled', 'done', 'noshow', 'cancelled')),
            CONSTRAINT [CK_Appointments_Minutes] CHECK ([Minutes] BETWEEN 5 AND 240),
            CONSTRAINT [CK_Appointments_Person] CHECK ([MemberId] IS NOT NULL OR [PersonName] IS NOT NULL)
        );
        PRINT 'Created [YSA].[Appointments]';
    END;

    -- The filtered indexes go through sp_executesql: the table may have been created in this batch.
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Appointments') AND [name] = N'IX_Appointments_AppointmentDate')
        EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_Appointments_AppointmentDate] ON [YSA].[Appointments] ([AppointmentDate], [StartTime])
            WHERE [IsActive] = 1;';

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Appointments') AND [name] = N'IX_Appointments_MemberId')
        EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_Appointments_MemberId] ON [YSA].[Appointments] ([MemberId], [AppointmentDate])
            WHERE [IsActive] = 1 AND [MemberId] IS NOT NULL;';

    -- Seed the reasons (skips codes that exist, so names changed in the page are kept).
    INSERT INTO [YSA].[AppointmentReasons] ([Code], [NameEs], [NameEn], [SortOrder], [Minutes])
    SELECT s.[Code], s.[NameEs], s.[NameEn], s.[SortOrder], s.[Minutes]
    FROM (VALUES
        ('temple',     N'Entrevista para la recomendación del templo', N'Temple recommend interview', 10, 15),
        ('followup',   N'Visita de seguimiento',                       N'Follow-up visit',             20, 30),
        ('counseling', N'Consejería',                                  N'Counseling',                  30, 30),
        ('tithing',    N'Declaración de diezmos',                      N'Tithing declaration',         40, 10),
        ('calling',    N'Entrevista para un llamamiento',              N'Calling interview',           50, 15),
        ('other',      N'Otro',                                        N'Other',                       90, 15)
    ) AS s ([Code], [NameEs], [NameEn], [SortOrder], [Minutes])
    WHERE NOT EXISTS (SELECT 1 FROM [YSA].[AppointmentReasons] r WHERE r.[Code] = s.[Code]);

    -- Seed the weekly hours (skips weekdays that have a row).
    INSERT INTO [YSA].[AppointmentHours] ([Weekday], [StartTime], [EndTime])
    SELECT s.[Weekday], s.[StartTime], s.[EndTime]
    FROM (VALUES
        (CAST(0 AS tinyint), CAST('11:00' AS time(0)), CAST('13:00' AS time(0))),
        (CAST(2 AS tinyint), CAST('19:30' AS time(0)), CAST('21:30' AS time(0))),
        (CAST(4 AS tinyint), CAST('19:30' AS time(0)), CAST('21:30' AS time(0)))
    ) AS s ([Weekday], [StartTime], [EndTime])
    WHERE NOT EXISTS (SELECT 1 FROM [YSA].[AppointmentHours] h WHERE h.[Weekday] = s.[Weekday]);

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add the bishop''s appointment schedule (YSA.Appointments, AppointmentReasons, AppointmentHours, AppointmentDays)', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
