/*
Migration: 20261221_1400_AddYSA_AppointmentReasonAnswer
Author: Andres Sosa (with Claude)
Date: 2026-12-21
Description: The secretaries send the person a link (WhatsApp, text message or email) where they say what the
  appointment is for: a reason from the list, and in their own words when they pick "Otro".
  YSA.Appointments.ReasonDetail     - what the person wrote (required with "other"; optional otherwise).
  YSA.Appointments.ReasonAnsweredAt - when the person answered on the link (NULL: they have not).
Dependencies:
  20261209_0300_AddYSA_AppointmentConfirmed
Rollback:
  ALTER TABLE [YSA].[Appointments] DROP COLUMN [ReasonDetail], [ReasonAnsweredAt];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261221_1400_AddYSA_AppointmentReasonAnswer';
Expected impact: two new NULL columns on YSA.Appointments. Existing appointments show as not answered.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261221_1400_AddYSA_AppointmentReasonAnswer';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF COL_LENGTH(N'YSA.Appointments', N'ConfirmedAt') IS NULL
        THROW 50001, 'The reason answer needs 20261209_0300_AddYSA_AppointmentConfirmed.', 1;

    IF COL_LENGTH(N'YSA.Appointments', N'ReasonDetail') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Appointments] ADD [ReasonDetail] [nvarchar](500) NULL;
        PRINT 'Added [YSA].[Appointments].[ReasonDetail]';
    END;
    IF COL_LENGTH(N'YSA.Appointments', N'ReasonAnsweredAt') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Appointments] ADD [ReasonAnsweredAt] [datetimeoffset](7) NULL;
        PRINT 'Added [YSA].[Appointments].[ReasonAnsweredAt]';
    END;

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'The person says what the appointment is for: YSA.Appointments.ReasonDetail, ReasonAnsweredAt', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
