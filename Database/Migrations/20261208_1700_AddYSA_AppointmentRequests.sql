/*
Migration: 20261208_1700_AddYSA_AppointmentRequests
Author: Andres Sosa (with Claude)
Date: 2026-12-08
Description: Members ask for an appointment with the bishop on the public page (/cita); the secretaries approve it,
  decline it or propose another time, and tell the member by the channel the member chose.
  YSA.Appointments:
    Status                 - adds requested (asked on the public page, waiting), proposed (the secretaries offer
                             another time, waiting for the member) and declined.
    ContactPhone, ContactEmail, ContactChannel (whatsapp, sms, email)
                           - how to reach the person and how they prefer.
    RequestToken           - the person's private status link (/cita?t=...). Nobody else can guess it.
    RequestMessage         - what the person wrote when asking (optional).
    RequestedAt            - when it came from the public page (NULL: booked by the secretaries).
    NotifiedStatus         - the status the person was last told about (the page's "Avisar" button sets it).
  YSA.AppointmentReasons.IsPublic - members may pick this reason on the public page (default 1; 'calling' is 0,
                             since the bishopric calls those interviews).
Dependencies:
  20261207_2300_AddYSA_Appointments
Rollback:
  DROP INDEX [UX_Appointments_RequestToken] ON [YSA].[Appointments];
  ALTER TABLE [YSA].[Appointments] DROP CONSTRAINT [CK_Appointments_ContactChannel];
  ALTER TABLE [YSA].[Appointments] DROP COLUMN [ContactPhone], [ContactEmail], [ContactChannel], [RequestToken],
    [RequestMessage], [RequestedAt], [NotifiedStatus];
  (first set any requested/proposed/declined rows to cancelled) ALTER TABLE [YSA].[Appointments] DROP CONSTRAINT [CK_Appointments_Status];
  ALTER TABLE [YSA].[Appointments] ADD CONSTRAINT [CK_Appointments_Status] CHECK ([Status] IN ('scheduled', 'done', 'noshow', 'cancelled'));
  ALTER TABLE [YSA].[AppointmentReasons] DROP CONSTRAINT [DF_AppointmentReasons_IsPublic];
  ALTER TABLE [YSA].[AppointmentReasons] DROP COLUMN [IsPublic];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261208_1700_AddYSA_AppointmentRequests';
Expected impact: new NULL columns on YSA.Appointments, a wider status check, one new bit on YSA.AppointmentReasons.
  Existing rows keep their values ('calling' becomes not public).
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261208_1700_AddYSA_AppointmentRequests';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.Appointments', N'U') IS NULL
        THROW 50001, 'Appointment requests need YSA.Appointments (20261207_2300_AddYSA_Appointments).', 1;

    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_Appointments_Status' AND [parent_object_id] = OBJECT_ID(N'YSA.Appointments'))
        ALTER TABLE [YSA].[Appointments] DROP CONSTRAINT [CK_Appointments_Status];
    ALTER TABLE [YSA].[Appointments] ADD CONSTRAINT [CK_Appointments_Status]
        CHECK ([Status] IN ('requested', 'proposed', 'scheduled', 'done', 'noshow', 'cancelled', 'declined'));
    PRINT 'Widened [CK_Appointments_Status]';

    IF COL_LENGTH(N'YSA.Appointments', N'ContactPhone') IS NULL
        ALTER TABLE [YSA].[Appointments] ADD [ContactPhone] [nvarchar](40) NULL;
    IF COL_LENGTH(N'YSA.Appointments', N'ContactEmail') IS NULL
        ALTER TABLE [YSA].[Appointments] ADD [ContactEmail] [nvarchar](200) NULL;
    IF COL_LENGTH(N'YSA.Appointments', N'ContactChannel') IS NULL
        ALTER TABLE [YSA].[Appointments] ADD [ContactChannel] [varchar](10) NULL;
    IF COL_LENGTH(N'YSA.Appointments', N'RequestToken') IS NULL
        ALTER TABLE [YSA].[Appointments] ADD [RequestToken] [uniqueidentifier] NULL;
    IF COL_LENGTH(N'YSA.Appointments', N'RequestMessage') IS NULL
        ALTER TABLE [YSA].[Appointments] ADD [RequestMessage] [nvarchar](1000) NULL;
    IF COL_LENGTH(N'YSA.Appointments', N'RequestedAt') IS NULL
        ALTER TABLE [YSA].[Appointments] ADD [RequestedAt] [datetimeoffset](7) NULL;
    IF COL_LENGTH(N'YSA.Appointments', N'NotifiedStatus') IS NULL
        ALTER TABLE [YSA].[Appointments] ADD [NotifiedStatus] [varchar](10) NULL;
    PRINT 'Added the request columns to [YSA].[Appointments]';

    -- Through sp_executesql: the columns were added in this batch.
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_Appointments_ContactChannel')
        EXEC sys.sp_executesql N'ALTER TABLE [YSA].[Appointments] ADD CONSTRAINT [CK_Appointments_ContactChannel] CHECK ([ContactChannel] IS NULL OR [ContactChannel] IN (''whatsapp'', ''sms'', ''email''));';
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Appointments') AND [name] = N'UX_Appointments_RequestToken')
        EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_Appointments_RequestToken] ON [YSA].[Appointments] ([RequestToken]) WHERE [RequestToken] IS NOT NULL;';

    IF COL_LENGTH(N'YSA.AppointmentReasons', N'IsPublic') IS NULL
    BEGIN
        ALTER TABLE [YSA].[AppointmentReasons] ADD [IsPublic] [bit] NOT NULL CONSTRAINT [DF_AppointmentReasons_IsPublic] DEFAULT ((1));
        EXEC sys.sp_executesql N'UPDATE [YSA].[AppointmentReasons] SET [IsPublic] = 0 WHERE [Code] = ''calling'';';
        PRINT 'Added [YSA].[AppointmentReasons].[IsPublic]';
    END;

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Appointment requests from the public page (/cita): statuses, contact, status link; public reasons', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
