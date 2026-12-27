/*
Migration: 20261227_1500_AddYSA_MentorshipPlans
Author: Andres Sosa (with Claude)
Date: 2026-12-27
Description: The individual ministering plan (Plan de Ministración Individual) of each potential missionary in the
  mentorship program, from the Utah Area missionary brigades' paper form.
  YSA.MentorshipPlans - one active plan per PM (YSA.MentorshipPeople): ward and stake; when each "ministrar, nutrir e
                        invitar" step was done (visited, parents interviewed, ministering brothers assigned, brought to
                        the missionary brigade, enrolled in mission and temple prep); Progress, a JSON of how they are
                        doing in each area (spiritual, financial, emotional, social, physical) with a note; their
                        biggest challenge, other personal and family challenges, the ministering plan for them and
                        their family, and family goals. Proxy prefix YSMI.
  Worthiness is not kept: the form leaves it to bishops and stake presidents.
  Only the PM's mentor, their manager and the bishopric see and change it; the ward mission leader reads it without the
  emotional and health items. The PM does not see it.
Dependencies:
  20261214_1500_AddYSA_Mentorship (YSA.MentorshipPeople)
Rollback:
  DROP TABLE [YSA].[MentorshipPlans];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261227_1500_AddYSA_MentorshipPlans';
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261227_1500_AddYSA_MentorshipPlans';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.MentorshipPeople', N'U') IS NULL
        THROW 50001, 'The ministering plans need YSA.MentorshipPeople (20261214_1500_AddYSA_Mentorship).', 1;

    IF OBJECT_ID(N'YSA.MentorshipPlans', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[MentorshipPlans]
        (
            [MentorshipPlanID] [int] IDENTITY(1,1) NOT NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            -- The potential missionary (YSA.MentorshipPeople, Kind pm).
            [PersonId] [int] NOT NULL,
            [Ward] [nvarchar](100) NULL,
            [Stake] [nvarchar](100) NULL,
            -- Ministrar, nutrir e invitar: when each step was done (NULL: not yet).
            [VisitedOn] [date] NULL,
            [InterviewedOn] [date] NULL,
            [MinistersOn] [date] NULL,
            [BrigadeOn] [date] NULL,
            [PrepClassOn] [date] NULL,
            -- Ayudar al joven a progresar: JSON {"item":{"s":"good|working|help","n":"note"}} for the items in
            -- MentorshipFacade.PlanItems (spiritual, financial, emotional, social, physical).
            [Progress] [nvarchar](max) NULL,
            -- Plan individual.
            [BiggestChallenge] [nvarchar](2000) NULL,
            [OtherChallenges] [nvarchar](2000) NULL,
            [MinisteringPlan] [nvarchar](4000) NULL,
            [FamilyGoals] [nvarchar](2000) NULL,
            -- Name of who saved it last.
            [UpdatedBy] [nvarchar](200) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MentorshipPlans_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MentorshipPlans_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPlans_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipPlans_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPlans_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipPlans_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPlans_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_MentorshipPlans] PRIMARY KEY CLUSTERED ([MentorshipPlanID] ASC),
            CONSTRAINT [FK_MentorshipPlans_Person] FOREIGN KEY ([PersonId]) REFERENCES [YSA].[MentorshipPeople] ([MentorshipPersonID]),
            CONSTRAINT [UQ_MentorshipPlans_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_MentorshipPlans_Progress] CHECK ([Progress] IS NULL OR ISJSON([Progress]) = 1)
        );
        PRINT 'Created [YSA].[MentorshipPlans]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MentorshipPlans') AND [name] = N'UX_MentorshipPlans_PersonId')
        CREATE UNIQUE NONCLUSTERED INDEX [UX_MentorshipPlans_PersonId] ON [YSA].[MentorshipPlans] ([PersonId]) WHERE [IsActive] = 1;

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add YSA.MentorshipPlans (individual ministering plans)', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
