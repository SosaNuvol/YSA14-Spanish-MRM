/*
Migration: 20261206_0900_AddYSA_SacramentPrograms
Author: Andres Sosa (with Claude)
Date: 2026-12-04
Description: Sacrament meeting program, one per Sunday. Leaders fill it in during the week; the bishopric reviews and
  approves it in their Sunday meeting.
  YSA.SacramentPrograms - one row per Sunday (UX_SacramentPrograms_ProgramDate: at most one active program per date;
                          CK_SacramentPrograms_Sunday: the date is a Sunday). Who presides and conducts, organist,
                          chorister, hymns, prayers, announcements, releases, sustainings, other ward business, and
                          the speakers and music after the sacrament (Parts, a JSON array). Status draft, ready
                          (ready for the bishopric) or approved. Proxy prefix YSSP.
Dependencies:
  20261130_1600_CreateYSA_Schema (schema YSA)
Rollback:
  DROP TABLE [YSA].[SacramentPrograms];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261206_0900_AddYSA_SacramentPrograms';
Expected impact: one new empty table. No existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261206_0900_AddYSA_SacramentPrograms';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF SCHEMA_ID(N'YSA') IS NULL
        THROW 50001, 'Sacrament programs need the YSA schema (20261130_1600_CreateYSA_Schema).', 1;

    IF OBJECT_ID(N'YSA.SacramentPrograms', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[SacramentPrograms]
        (
            [SacramentProgramID] [int] IDENTITY(1,1) NOT NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            [ProgramDate] [date] NOT NULL,
            -- regular, fast (fast and testimony meeting), conference (stake or general conference: no ward meeting), other.
            [MeetingType] [varchar](12) NOT NULL CONSTRAINT [DF_SacramentPrograms_MeetingType] DEFAULT ('regular'),
            [Presiding] [nvarchar](150) NULL,
            [Conducting] [nvarchar](150) NULL,
            [Organist] [nvarchar](150) NULL,
            [Chorister] [nvarchar](150) NULL,
            [OpeningHymn] [nvarchar](150) NULL,
            [OpeningPrayer] [nvarchar](150) NULL,
            -- One item per line.
            [Announcements] [nvarchar](4000) NULL,
            [Releases] [nvarchar](4000) NULL,
            [Sustainings] [nvarchar](4000) NULL,
            -- Other ward or stake business: confirmations, priesthood ordinations, baby blessings, stake business.
            [WardBusiness] [nvarchar](4000) NULL,
            [SacramentHymn] [nvarchar](150) NULL,
            -- After the sacrament, in order: JSON array of {"type","name","topic","memberId"}; type is talk, youth,
            -- testimony, hymn (intermediate hymn), musical (musical number) or other.
            [Parts] [nvarchar](max) NULL,
            [ClosingHymn] [nvarchar](150) NULL,
            [ClosingPrayer] [nvarchar](150) NULL,
            -- For the bishopric and leaders; not part of the printed program.
            [Notes] [nvarchar](4000) NULL,
            -- draft, ready (ready for the bishopric to review), approved (reviewed in the bishopric meeting).
            [Status] [varchar](10) NOT NULL CONSTRAINT [DF_SacramentPrograms_Status] DEFAULT ('draft'),
            [ApprovedBy] [nvarchar](256) NULL,
            [ApprovedDate] [datetimeoffset](7) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_SacramentPrograms_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_SacramentPrograms_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SacramentPrograms_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_SacramentPrograms_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SacramentPrograms_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_SacramentPrograms_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SacramentPrograms_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_SacramentPrograms] PRIMARY KEY CLUSTERED ([SacramentProgramID] ASC),
            CONSTRAINT [UQ_SacramentPrograms_Proxy] UNIQUE ([Proxy]),
            -- 1900-01-07 was a Sunday; this does not depend on SET DATEFIRST.
            CONSTRAINT [CK_SacramentPrograms_Sunday] CHECK (DATEDIFF(DAY, '19000107', [ProgramDate]) % 7 = 0),
            CONSTRAINT [CK_SacramentPrograms_MeetingType] CHECK ([MeetingType] IN ('regular', 'fast', 'conference', 'other')),
            CONSTRAINT [CK_SacramentPrograms_Status] CHECK ([Status] IN ('draft', 'ready', 'approved')),
            CONSTRAINT [CK_SacramentPrograms_Parts] CHECK ([Parts] IS NULL OR ISJSON([Parts]) = 1)
        );
        PRINT 'Created [YSA].[SacramentPrograms]';
    END;

    -- One program per Sunday. A deleted program (IsActive = 0) frees its date.
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.SacramentPrograms') AND [name] = N'UX_SacramentPrograms_ProgramDate')
        CREATE UNIQUE NONCLUSTERED INDEX [UX_SacramentPrograms_ProgramDate] ON [YSA].[SacramentPrograms] ([ProgramDate] DESC) WHERE [IsActive] = 1;

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add YSA.SacramentPrograms (sacrament meeting program, one per Sunday)', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
