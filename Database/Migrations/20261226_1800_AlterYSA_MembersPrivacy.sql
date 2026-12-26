/*
Migration: 20261226_1800_AlterYSA_MembersPrivacy
Author: Andres Sosa (with Claude)
Date: 2026-12-26
Description: Members may keep their phone, email and address private. Then only the bishopric (SuperAdmin) and the
  clerks and secretaries (Admin) see them; other members (the ward directory) and Leaders do not.
  YSA.Members.PhonePrivate, EmailPrivate, AddressPrivate - bit, default 0 (not private).
  YSA.vwDirectory - a private phone or email is NULL.
  The member sets it in the app (signed in with the email on their record); the secretaries can set it too.
Dependencies:
  20261205_0900_AddYSA_CallingNodes (vwDirectory with CallingNodeCode)
Rollback:
  Recreate vwDirectory from 20261205_0900_AddYSA_CallingNodes, then
  ALTER TABLE [YSA].[Members] DROP CONSTRAINT [DF_Members_PhonePrivate], [DF_Members_EmailPrivate], [DF_Members_AddressPrivate];
  ALTER TABLE [YSA].[Members] DROP COLUMN [PhonePrivate], [EmailPrivate], [AddressPrivate];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261226_1800_AlterYSA_MembersPrivacy';
Expected impact: three new bit columns on YSA.Members (0 for everyone), and vwDirectory recreated. Nothing changes
  until someone marks something private.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261226_1800_AlterYSA_MembersPrivacy';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.CallingNodes', N'U') IS NULL
        THROW 50001, 'Members privacy needs 20261205_0900_AddYSA_CallingNodes.', 1;

    IF COL_LENGTH(N'YSA.Members', N'PhonePrivate') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Members] ADD [PhonePrivate] [bit] NOT NULL CONSTRAINT [DF_Members_PhonePrivate] DEFAULT ((0));
        PRINT 'Added [YSA].[Members].[PhonePrivate]';
    END;
    IF COL_LENGTH(N'YSA.Members', N'EmailPrivate') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Members] ADD [EmailPrivate] [bit] NOT NULL CONSTRAINT [DF_Members_EmailPrivate] DEFAULT ((0));
        PRINT 'Added [YSA].[Members].[EmailPrivate]';
    END;
    IF COL_LENGTH(N'YSA.Members', N'AddressPrivate') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Members] ADD [AddressPrivate] [bit] NOT NULL CONSTRAINT [DF_Members_AddressPrivate] DEFAULT ((0));
        PRINT 'Added [YSA].[Members].[AddressPrivate]';
    END;

    -- The directory leaves out what a member keeps private (dynamic SQL: the columns above are new in this batch).
    EXEC sys.sp_executesql N'CREATE OR ALTER VIEW [YSA].[vwDirectory]
AS
-- The ward directory: who currently holds which calling, with their contact details and photo, and the calling''s
-- catalog node (YSA.CallingNodes code; the page groups the directory by its path). This is the only data a Member
-- can read. CallingNodeCode is NULL, and the organization columns are the old ones, for a calling that still
-- needs review. A phone or email the member keeps private (YSA.Members.PhonePrivate, EmailPrivate) is NULL here.
SELECT
    c.[Proxy]           AS [CallingProxy],
    o.[Code]            AS [OrganizationCode],
    o.[NameEs]          AS [OrganizationNameEs],
    o.[NameEn]          AS [OrganizationNameEn],
    o.[SortOrder]       AS [OrganizationSortOrder],
    n.[Code]            AS [CallingNodeCode],
    c.[Position],
    c.[SinceDate],
    m.[Proxy]           AS [MemberProxy],
    m.[GivenNames],
    m.[Surnames],
    m.[PreferredName],
    c.[PersonName],
    CASE WHEN m.[PhonePrivate] = 1 THEN NULL ELSE m.[Phone] END     AS [Phone],
    CASE WHEN m.[PhonePrivate] = 1 THEN NULL ELSE m.[PhoneE164] END AS [PhoneE164],
    CASE WHEN m.[EmailPrivate] = 1 THEN NULL ELSE m.[Email] END     AS [Email],
    p.[Proxy]           AS [PhotoProxy]
FROM [YSA].[Callings] c
LEFT JOIN [YSA].[Organizations] o ON o.[OrganizationID] = c.[OrganizationId]
LEFT JOIN [YSA].[CallingNodes] n ON n.[CallingNodeID] = c.[CallingNodeId]
LEFT JOIN [YSA].[Members] m ON m.[MemberID] = c.[MemberId] AND m.[IsActive] = 1
LEFT JOIN [YSA].[Photos] p ON p.[PhotoID] = m.[PhotoId] AND p.[IsActive] = 1
WHERE c.[IsActive] = 1
  AND c.[Kind] = ''call''
  AND c.[IsDone] = 1
  AND c.[IsReleased] = 0;';
    PRINT 'Altered [YSA].[vwDirectory]';

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Members keep phone, email and address private: YSA.Members.PhonePrivate, EmailPrivate, AddressPrivate; vwDirectory', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
