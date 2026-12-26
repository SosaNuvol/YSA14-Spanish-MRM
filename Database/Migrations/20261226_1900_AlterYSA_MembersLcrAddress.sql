/*
Migration: 20261226_1900_AlterYSA_MembersLcrAddress
Author: Andres Sosa (with Claude)
Date: 2026-12-26
Description: The member's current address lives on the member (AddressStreet1 ... AddressCountry). LCR's address is
  often out of date, so it is now kept apart, to compare the two and update LCR:
  YSA.Members.LcrAddressStreet1, LcrAddressStreet2, LcrAddressCity, LcrAddressState, LcrAddressPostalCode,
    LcrAddressCountry - the address LCR has, as the last LCR reports had it (Import-LcrReports.ps1), or the member's
    address once a secretary marks it "Ya actualizado en LCR".
  YSA.Members.LcrAddressDate - when LCR's address above was last read or marked.
  YSA.Members.LcrUpdatedDate, LcrUpdatedBy - when and who (sign-in email) marked "Ya actualizado en LCR".
  YSA.Members.AddressConfirmedDate, AddressConfirmedBy, AddressConfirmedHow - when, who (sign-in email) and how the
    member's address was last confirmed: staff (typed or confirmed in Miembros), cita (the new address the member gave
    on /cita, applied by a secretary), cita-same (the member said on /cita it is still current). NULL: never
    confirmed (for example, filled from LCR).
  Only the bishopric (SuperAdmin) and the clerks and secretaries (Admin) read or set these.
Dependencies:
  20261130_1900_AddYSA_MembersBirthDateAddress (the address columns)
Rollback:
  ALTER TABLE [YSA].[Members] DROP CONSTRAINT [CK_Members_AddressConfirmedHow];
  ALTER TABLE [YSA].[Members] DROP COLUMN [LcrAddressStreet1], [LcrAddressStreet2], [LcrAddressCity], [LcrAddressState],
    [LcrAddressPostalCode], [LcrAddressCountry], [LcrAddressDate], [LcrUpdatedDate], [LcrUpdatedBy],
    [AddressConfirmedDate], [AddressConfirmedBy], [AddressConfirmedHow];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261226_1900_AlterYSA_MembersLcrAddress';
Expected impact: twelve new NULL columns on YSA.Members. No existing data changes. LCR's address fills in with the
  next Import-LcrReports.ps1 run.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261226_1900_AlterYSA_MembersLcrAddress';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF COL_LENGTH(N'YSA.Members', N'AddressStreet1') IS NULL
        THROW 50001, 'The LCR address needs 20261130_1900_AddYSA_MembersBirthDateAddress.', 1;

    IF COL_LENGTH(N'YSA.Members', N'LcrAddressStreet1') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Members] ADD
            [LcrAddressStreet1]    [nvarchar](150)     NULL,
            [LcrAddressStreet2]    [nvarchar](150)     NULL,
            [LcrAddressCity]       [nvarchar](100)     NULL,
            [LcrAddressState]      [nvarchar](100)     NULL,
            [LcrAddressPostalCode] [nvarchar](20)      NULL,
            [LcrAddressCountry]    [nvarchar](100)     NULL,
            [LcrAddressDate]       [datetimeoffset](7) NULL,
            [LcrUpdatedDate]       [datetimeoffset](7) NULL,
            [LcrUpdatedBy]         [nvarchar](254)     NULL;
        PRINT 'Added [YSA].[Members].[LcrAddress*], [LcrAddressDate], [LcrUpdatedDate], [LcrUpdatedBy]';
    END;

    IF COL_LENGTH(N'YSA.Members', N'AddressConfirmedDate') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Members] ADD
            [AddressConfirmedDate] [datetimeoffset](7) NULL,
            [AddressConfirmedBy]   [nvarchar](254)     NULL,
            [AddressConfirmedHow]  [varchar](20)       NULL;
        PRINT 'Added [YSA].[Members].[AddressConfirmedDate], [AddressConfirmedBy], [AddressConfirmedHow]';
    END;

    -- Dynamic SQL: the column is new in this batch.
    IF OBJECT_ID(N'YSA.CK_Members_AddressConfirmedHow', N'C') IS NULL
    BEGIN
        EXEC sys.sp_executesql N'ALTER TABLE [YSA].[Members] ADD CONSTRAINT [CK_Members_AddressConfirmedHow]
            CHECK ([AddressConfirmedHow] IS NULL OR [AddressConfirmedHow] IN (''staff'', ''cita'', ''cita-same''));';
        PRINT 'Added [CK_Members_AddressConfirmedHow]';
    END;

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'LCR address kept apart from the member''s current address, and when and how each was confirmed: YSA.Members.LcrAddress*, LcrAddressDate, LcrUpdated*, AddressConfirmed*', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
