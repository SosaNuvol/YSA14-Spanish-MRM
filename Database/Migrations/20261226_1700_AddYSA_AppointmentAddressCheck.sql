/*
Migration: 20261226_1700_AddYSA_AppointmentAddressCheck
Author: Andres Sosa (with Claude)
Date: 2026-12-26
Description: The public request page (/cita) asks whether the ward has the person's current address and, if not, for
  the new one. The page never shows the address on file (it is public and does not know who is typing), and never
  changes YSA.Members: the secretaries see the new address in the Cita dialog and put it in Miembros with one button.
  YSA.Appointments.AddressCurrent       - 1: the person said their address has not changed; 0: they wrote a new one;
                                          NULL: not asked (booked by the secretaries, or before this migration).
  YSA.Appointments.NewAddressStreet1 ... NewAddressPostalCode - the address they wrote.
Dependencies:
  20261221_1400_AddYSA_AppointmentReasonAnswer
Rollback:
  ALTER TABLE [YSA].[Appointments] DROP COLUMN [AddressCurrent], [NewAddressStreet1], [NewAddressStreet2],
    [NewAddressCity], [NewAddressState], [NewAddressPostalCode];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261226_1700_AddYSA_AppointmentAddressCheck';
Expected impact: six new NULL columns on YSA.Appointments. Existing appointments show as not asked.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261226_1700_AddYSA_AppointmentAddressCheck';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF COL_LENGTH(N'YSA.Appointments', N'ReasonAnsweredAt') IS NULL
        THROW 50001, 'The address check needs 20261221_1400_AddYSA_AppointmentReasonAnswer.', 1;

    IF COL_LENGTH(N'YSA.Appointments', N'AddressCurrent') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Appointments] ADD [AddressCurrent] [bit] NULL;
        PRINT 'Added [YSA].[Appointments].[AddressCurrent]';
    END;
    IF COL_LENGTH(N'YSA.Appointments', N'NewAddressStreet1') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Appointments] ADD [NewAddressStreet1] [nvarchar](150) NULL;
        PRINT 'Added [YSA].[Appointments].[NewAddressStreet1]';
    END;
    IF COL_LENGTH(N'YSA.Appointments', N'NewAddressStreet2') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Appointments] ADD [NewAddressStreet2] [nvarchar](150) NULL;
        PRINT 'Added [YSA].[Appointments].[NewAddressStreet2]';
    END;
    IF COL_LENGTH(N'YSA.Appointments', N'NewAddressCity') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Appointments] ADD [NewAddressCity] [nvarchar](100) NULL;
        PRINT 'Added [YSA].[Appointments].[NewAddressCity]';
    END;
    IF COL_LENGTH(N'YSA.Appointments', N'NewAddressState') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Appointments] ADD [NewAddressState] [nvarchar](100) NULL;
        PRINT 'Added [YSA].[Appointments].[NewAddressState]';
    END;
    IF COL_LENGTH(N'YSA.Appointments', N'NewAddressPostalCode') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Appointments] ADD [NewAddressPostalCode] [nvarchar](20) NULL;
        PRINT 'Added [YSA].[Appointments].[NewAddressPostalCode]';
    END;

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'The public request asks for the current address: YSA.Appointments.AddressCurrent, NewAddress*', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
