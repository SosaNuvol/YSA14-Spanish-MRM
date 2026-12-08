/*
Migration: 20261208_1500_AddYSA_MemberNotes
Author: Andres Sosa (with Claude)
Date: 2026-12-08
Description: The bishop's private notes on members, and who may read them.
  YSA.MemberNotes          - personal information per member (profile), dated notes (note) and notes from an
                             appointment (appointment). Proxy prefix YSMN.
  YSA.AppUsers.CanReadNotes - new bit, default 0. Only a SuperAdmin with it reads or writes notes; only someone who
                             has it can give it to (or take it from) someone else. Nobody has it after this migration:
                             set it with Database/Scripts/admin/Set-NotesAccess.ps1 (emails never go in the repository).
Dependencies:
  20261207_2300_AddYSA_Appointments (YSA.Appointments)
Rollback:
  DROP TABLE [YSA].[MemberNotes];
  ALTER TABLE [YSA].[AppUsers] DROP CONSTRAINT [DF_AppUsers_CanReadNotes];
  ALTER TABLE [YSA].[AppUsers] DROP COLUMN [CanReadNotes];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261208_1500_AddYSA_MemberNotes';
Expected impact: one new empty table; one new NOT NULL bit (default 0) on YSA.AppUsers. No existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261208_1500_AddYSA_MemberNotes';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.Appointments', N'U') IS NULL
        THROW 50001, 'Member notes need YSA.Appointments (20261207_2300_AddYSA_Appointments).', 1;

    IF COL_LENGTH(N'YSA.AppUsers', N'CanReadNotes') IS NULL
    BEGIN
        ALTER TABLE [YSA].[AppUsers] ADD [CanReadNotes] [bit] NOT NULL CONSTRAINT [DF_AppUsers_CanReadNotes] DEFAULT ((0));
        PRINT 'Added [YSA].[AppUsers].[CanReadNotes]';
    END;

    IF OBJECT_ID(N'YSA.MemberNotes', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[MemberNotes]
        (
            [MemberNoteID] [int] IDENTITY(1,1) NOT NULL,
            -- The member: required for a profile or a note; NULL for an appointment's notes (the member comes from the appointment).
            [MemberId] [int] NULL,
            -- The appointment, for the bishop's notes from it (Kind = appointment).
            [AppointmentId] [int] NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            -- profile: personal information (one per member); note: a dated note; appointment: notes from an appointment (one per appointment).
            [Kind] [varchar](12) NOT NULL CONSTRAINT [DF_MemberNotes_Kind] DEFAULT ('note'),
            [NoteDate] [date] NOT NULL,
            -- Markdown. Never rendered as HTML.
            [Body] [nvarchar](max) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MemberNotes_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MemberNotes_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MemberNotes_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MemberNotes_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MemberNotes_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MemberNotes_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MemberNotes_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_MemberNotes] PRIMARY KEY CLUSTERED ([MemberNoteID] ASC),
            CONSTRAINT [FK_MemberNotes_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
            CONSTRAINT [FK_MemberNotes_Appointments] FOREIGN KEY ([AppointmentId]) REFERENCES [YSA].[Appointments] ([AppointmentID]),
            CONSTRAINT [UQ_MemberNotes_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_MemberNotes_Kind] CHECK (([Kind] IN ('profile', 'note') AND [MemberId] IS NOT NULL AND [AppointmentId] IS NULL)
                OR ([Kind] = 'appointment' AND [MemberId] IS NULL AND [AppointmentId] IS NOT NULL))
        );
        PRINT 'Created [YSA].[MemberNotes]';
    END;

    -- The filtered indexes go through sp_executesql: the table may have been created in this batch.
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MemberNotes') AND [name] = N'UX_MemberNotes_Profile')
        EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_MemberNotes_Profile] ON [YSA].[MemberNotes] ([MemberId]) WHERE [Kind] = ''profile'' AND [IsActive] = 1;';

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MemberNotes') AND [name] = N'UX_MemberNotes_Appointment')
        EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_MemberNotes_Appointment] ON [YSA].[MemberNotes] ([AppointmentId]) WHERE [Kind] = ''appointment'' AND [IsActive] = 1;';

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MemberNotes') AND [name] = N'IX_MemberNotes_MemberId')
        EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_MemberNotes_MemberId] ON [YSA].[MemberNotes] ([MemberId], [NoteDate]) WHERE [IsActive] = 1 AND [MemberId] IS NOT NULL;';

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add YSA.MemberNotes and YSA.AppUsers.CanReadNotes (the bishop''s private notes)', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
