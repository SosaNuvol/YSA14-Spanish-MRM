/*
Migration: 20261130_1900_AddYSA_MembersBirthDateAddress
Author: Andres Sosa (with Claude)
Date: 2026-11-30
Description: Adds birth date and home address to YSA.Members, from the LCR membership export. Admins only: the API
  returns them to Admin/SuperAdmin and never to Members, and YSA.vwDirectory does not include them.
  New nullable columns (appended with ALTER TABLE ... ADD; the object file shows them with the other business columns):
    BirthDate          date            date of birth (age is computed from it when known)
    AddressStreet1     nvarchar(150)
    AddressStreet2     nvarchar(150)   apartment, unit
    AddressCity        nvarchar(100)
    AddressState       nvarchar(100)   state or province
    AddressPostalCode  nvarchar(20)
    AddressCountry     nvarchar(100)
Dependencies:
  20261130_1600_CreateYSA_Schema (YSA.Members)
Rollback:
  ALTER TABLE [YSA].[Members] DROP CONSTRAINT [CK_Members_BirthDate];
  ALTER TABLE [YSA].[Members] DROP COLUMN [BirthDate], [AddressStreet1], [AddressStreet2], [AddressCity],
      [AddressState], [AddressPostalCode], [AddressCountry];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261130_1900_AddYSA_MembersBirthDateAddress';
Expected impact: seven new NULL columns and one CHECK constraint on YSA.Members. No existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261130_1900_AddYSA_MembersBirthDateAddress';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.Members', N'U') IS NULL
        THROW 50001, 'Birth date and address need YSA.Members (20261130_1600_CreateYSA_Schema).', 1;

    IF COL_LENGTH(N'YSA.Members', N'BirthDate') IS NULL
        ALTER TABLE [YSA].[Members] ADD [BirthDate] [date] NULL;
    IF COL_LENGTH(N'YSA.Members', N'AddressStreet1') IS NULL
        ALTER TABLE [YSA].[Members] ADD [AddressStreet1] [nvarchar](150) NULL;
    IF COL_LENGTH(N'YSA.Members', N'AddressStreet2') IS NULL
        ALTER TABLE [YSA].[Members] ADD [AddressStreet2] [nvarchar](150) NULL;
    IF COL_LENGTH(N'YSA.Members', N'AddressCity') IS NULL
        ALTER TABLE [YSA].[Members] ADD [AddressCity] [nvarchar](100) NULL;
    IF COL_LENGTH(N'YSA.Members', N'AddressState') IS NULL
        ALTER TABLE [YSA].[Members] ADD [AddressState] [nvarchar](100) NULL;
    IF COL_LENGTH(N'YSA.Members', N'AddressPostalCode') IS NULL
        ALTER TABLE [YSA].[Members] ADD [AddressPostalCode] [nvarchar](20) NULL;
    IF COL_LENGTH(N'YSA.Members', N'AddressCountry') IS NULL
        ALTER TABLE [YSA].[Members] ADD [AddressCountry] [nvarchar](100) NULL;
    PRINT 'Columns on [YSA].[Members] are in place';

    -- The constraint references a column added in this batch, so it goes through sp_executesql.
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_Members_BirthDate'
                     AND [parent_object_id] = OBJECT_ID(N'YSA.Members'))
        EXEC sys.sp_executesql N'ALTER TABLE [YSA].[Members] ADD CONSTRAINT [CK_Members_BirthDate] CHECK ([BirthDate] IS NULL OR [BirthDate] >= ''1900-01-01'');';

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add BirthDate and address columns to YSA.Members (admins only)', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
