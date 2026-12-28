/*
Migration: 20261228_2200_AddYSA_MissionPapers
Author: Andres Sosa (with Claude)
Date: 2026-12-28
Description: Mission papers in the mentorship program: future missionaries track their paperwork, pick a doctor and a
  dentist for their physical and dental exams, and the doctor or dentist uploads the completed form to their profile
  for the clerks to retrieve.
  YSA.MedicalProviders       - doctors and dentists who signed up (/proveedor) or were added; the bishopric approves
                               each one before future missionaries see them. Proxy prefix YSMD.
  YSA.MedicalPractices       - each provider's practices (addresses); several per provider. Proxy prefix YSMO.
  YSA.MissionPapers          - one per PM: the doctor, the dentist and the practices they picked, and when each step of
                               the paperwork was done (Steps JSON). Proxy prefix YSMR.
  YSA.MedicalForms           - the blank exam forms (PersonId NULL) and the completed forms uploaded to a PM's profile,
                               bytes included, with who retrieved them and when. Proxy prefix YSMF.
  YSA.MedicalProviderReviews - a PM's stars and comment about the provider they went to. Proxy prefix YSMV.
Dependencies:
  20261214_1500_AddYSA_Mentorship (YSA.MentorshipPeople)
Rollback:
  DROP TABLE [YSA].[MedicalProviderReviews];
  DROP TABLE [YSA].[MedicalForms];
  DROP TABLE [YSA].[MissionPapers];
  DROP TABLE [YSA].[MedicalPractices];
  DROP TABLE [YSA].[MedicalProviders];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261228_2200_AddYSA_MissionPapers';
Expected impact: five new empty tables. No existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261228_2200_AddYSA_MissionPapers';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.MentorshipPeople', N'U') IS NULL
        THROW 50001, 'The mission papers need YSA.MentorshipPeople (20261214_1500_AddYSA_Mentorship).', 1;

    IF OBJECT_ID(N'YSA.MedicalProviders', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[MedicalProviders]
        (
            [MedicalProviderID] [int] IDENTITY(1,1) NOT NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            -- doctor (physical exam: a licensed physician, NP or PA) or dentist (dental exam).
            [Kind] [varchar](10) NOT NULL,
            [ProviderName] [nvarchar](200) NOT NULL,
            -- MD, DO, DDS, DMD, NP, PA...
            [Credentials] [nvarchar](50) NULL,
            [LicenseNumber] [nvarchar](50) NULL,
            [LicenseState] [nvarchar](30) NULL,
            -- Lower case: the address they sign in with.
            [Email] [nvarchar](254) NOT NULL,
            [Phone] [nvarchar](40) NULL,
            -- Languages they see patients in (e.g. "Español, English").
            [Languages] [nvarchar](100) NULL,
            [About] [nvarchar](1000) NULL,
            -- pending (signed up, waiting for the bishopric), approved or declined.
            [Status] [varchar](10) NOT NULL CONSTRAINT [DF_MedicalProviders_Status] DEFAULT ('pending'),
            [DecisionNote] [nvarchar](500) NULL,
            [DecidedBy] [nvarchar](200) NULL,
            [DecidedDate] [datetimeoffset](7) NULL,
            -- public (the sign-up page) or staff (added by the bishopric or the clerks).
            [Source] [varchar](10) NOT NULL CONSTRAINT [DF_MedicalProviders_Source] DEFAULT ('public'),
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MedicalProviders_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MedicalProviders_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalProviders_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MedicalProviders_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalProviders_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MedicalProviders_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalProviders_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_MedicalProviders] PRIMARY KEY CLUSTERED ([MedicalProviderID] ASC),
            CONSTRAINT [UQ_MedicalProviders_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_MedicalProviders_Kind] CHECK ([Kind] IN ('doctor', 'dentist')),
            CONSTRAINT [CK_MedicalProviders_Status] CHECK ([Status] IN ('pending', 'approved', 'declined')),
            CONSTRAINT [CK_MedicalProviders_Source] CHECK ([Source] IN ('public', 'staff'))
        );
        PRINT 'Created [YSA].[MedicalProviders]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MedicalProviders') AND [name] = N'UX_MedicalProviders_Email')
        CREATE UNIQUE NONCLUSTERED INDEX [UX_MedicalProviders_Email] ON [YSA].[MedicalProviders] ([Email]) WHERE [IsActive] = 1;

    IF OBJECT_ID(N'YSA.MedicalPractices', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[MedicalPractices]
        (
            [MedicalPracticeID] [int] IDENTITY(1,1) NOT NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            [ProviderId] [int] NOT NULL,
            [PracticeName] [nvarchar](200) NULL,
            [Street] [nvarchar](200) NOT NULL,
            [City] [nvarchar](100) NOT NULL,
            [State] [nvarchar](30) NULL,
            [Zip] [nvarchar](20) NULL,
            [Phone] [nvarchar](40) NULL,
            -- Order on the provider's card.
            [SortOrder] [int] NOT NULL CONSTRAINT [DF_MedicalPractices_SortOrder] DEFAULT ((0)),
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MedicalPractices_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MedicalPractices_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalPractices_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MedicalPractices_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalPractices_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MedicalPractices_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalPractices_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_MedicalPractices] PRIMARY KEY CLUSTERED ([MedicalPracticeID] ASC),
            CONSTRAINT [UQ_MedicalPractices_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [FK_MedicalPractices_Provider] FOREIGN KEY ([ProviderId]) REFERENCES [YSA].[MedicalProviders] ([MedicalProviderID])
        );
        PRINT 'Created [YSA].[MedicalPractices]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MedicalPractices') AND [name] = N'IX_MedicalPractices_ProviderId')
        CREATE NONCLUSTERED INDEX [IX_MedicalPractices_ProviderId] ON [YSA].[MedicalPractices] ([ProviderId]) WHERE [IsActive] = 1;

    IF OBJECT_ID(N'YSA.MissionPapers', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[MissionPapers]
        (
            [MissionPaperID] [int] IDENTITY(1,1) NOT NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            -- The future missionary (YSA.MentorshipPeople, Kind pm).
            [PersonId] [int] NOT NULL,
            [DoctorId] [int] NULL,
            [DoctorPracticeId] [int] NULL,
            [DentistId] [int] NULL,
            [DentistPracticeId] [int] NULL,
            -- JSON {"step":{"on":"yyyy-MM-dd","note":"..."}} for the steps in MissionPapersFacade.Steps.
            [Steps] [nvarchar](max) NULL,
            -- Name of who saved it last.
            [UpdatedBy] [nvarchar](200) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MissionPapers_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MissionPapers_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MissionPapers_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MissionPapers_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MissionPapers_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MissionPapers_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MissionPapers_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_MissionPapers] PRIMARY KEY CLUSTERED ([MissionPaperID] ASC),
            CONSTRAINT [UQ_MissionPapers_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [FK_MissionPapers_Person] FOREIGN KEY ([PersonId]) REFERENCES [YSA].[MentorshipPeople] ([MentorshipPersonID]),
            CONSTRAINT [FK_MissionPapers_Doctor] FOREIGN KEY ([DoctorId]) REFERENCES [YSA].[MedicalProviders] ([MedicalProviderID]),
            CONSTRAINT [FK_MissionPapers_DoctorPractice] FOREIGN KEY ([DoctorPracticeId]) REFERENCES [YSA].[MedicalPractices] ([MedicalPracticeID]),
            CONSTRAINT [FK_MissionPapers_Dentist] FOREIGN KEY ([DentistId]) REFERENCES [YSA].[MedicalProviders] ([MedicalProviderID]),
            CONSTRAINT [FK_MissionPapers_DentistPractice] FOREIGN KEY ([DentistPracticeId]) REFERENCES [YSA].[MedicalPractices] ([MedicalPracticeID]),
            CONSTRAINT [CK_MissionPapers_Steps] CHECK ([Steps] IS NULL OR ISJSON([Steps]) = 1)
        );
        PRINT 'Created [YSA].[MissionPapers]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MissionPapers') AND [name] = N'UX_MissionPapers_PersonId')
        CREATE UNIQUE NONCLUSTERED INDEX [UX_MissionPapers_PersonId] ON [YSA].[MissionPapers] ([PersonId]) WHERE [IsActive] = 1;

    IF OBJECT_ID(N'YSA.MedicalForms', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[MedicalForms]
        (
            [MedicalFormID] [int] IDENTITY(1,1) NOT NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            -- The future missionary; NULL for a blank form.
            [PersonId] [int] NULL,
            -- The doctor or dentist who uploaded it; NULL when the clerks or the bishopric did.
            [ProviderId] [int] NULL,
            -- physical or dental.
            [Kind] [varchar](10) NOT NULL,
            [FileName] [nvarchar](200) NOT NULL,
            [ContentType] [varchar](50) NOT NULL,
            [SizeBytes] [int] NOT NULL,
            -- Lower-case hex SHA-256 of Content.
            [Sha256] [char](64) NOT NULL,
            [Content] [varbinary](max) NOT NULL,
            [UploadedBy] [nvarchar](200) NULL,
            -- The first time the bishopric or a clerk downloaded it (a completed form).
            [RetrievedBy] [nvarchar](200) NULL,
            [RetrievedDate] [datetimeoffset](7) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MedicalForms_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MedicalForms_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalForms_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MedicalForms_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalForms_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MedicalForms_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalForms_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_MedicalForms] PRIMARY KEY CLUSTERED ([MedicalFormID] ASC),
            CONSTRAINT [UQ_MedicalForms_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [FK_MedicalForms_Person] FOREIGN KEY ([PersonId]) REFERENCES [YSA].[MentorshipPeople] ([MentorshipPersonID]),
            CONSTRAINT [FK_MedicalForms_Provider] FOREIGN KEY ([ProviderId]) REFERENCES [YSA].[MedicalProviders] ([MedicalProviderID]),
            CONSTRAINT [CK_MedicalForms_Kind] CHECK ([Kind] IN ('physical', 'dental')),
            CONSTRAINT [CK_MedicalForms_ContentType] CHECK ([ContentType] IN ('application/pdf', 'image/jpeg', 'image/png')),
            CONSTRAINT [CK_MedicalForms_SizeBytes] CHECK ([SizeBytes] > 0 AND [SizeBytes] <= 10485760)
        );
        PRINT 'Created [YSA].[MedicalForms]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MedicalForms') AND [name] = N'IX_MedicalForms_PersonId')
        CREATE NONCLUSTERED INDEX [IX_MedicalForms_PersonId] ON [YSA].[MedicalForms] ([PersonId]) WHERE [IsActive] = 1;

    IF OBJECT_ID(N'YSA.MedicalProviderReviews', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[MedicalProviderReviews]
        (
            [MedicalProviderReviewID] [int] IDENTITY(1,1) NOT NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            [ProviderId] [int] NOT NULL,
            -- The future missionary who wrote it.
            [PersonId] [int] NOT NULL,
            [Rating] [tinyint] NOT NULL,
            [Comment] [nvarchar](1000) NULL,
            -- The bishopric took it off the list.
            [IsHidden] [bit] NOT NULL CONSTRAINT [DF_MedicalProviderReviews_IsHidden] DEFAULT ((0)),
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MedicalProviderReviews_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MedicalProviderReviews_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalProviderReviews_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MedicalProviderReviews_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalProviderReviews_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MedicalProviderReviews_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalProviderReviews_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_MedicalProviderReviews] PRIMARY KEY CLUSTERED ([MedicalProviderReviewID] ASC),
            CONSTRAINT [UQ_MedicalProviderReviews_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [FK_MedicalProviderReviews_Provider] FOREIGN KEY ([ProviderId]) REFERENCES [YSA].[MedicalProviders] ([MedicalProviderID]),
            CONSTRAINT [FK_MedicalProviderReviews_Person] FOREIGN KEY ([PersonId]) REFERENCES [YSA].[MentorshipPeople] ([MentorshipPersonID]),
            CONSTRAINT [CK_MedicalProviderReviews_Rating] CHECK ([Rating] BETWEEN 1 AND 5)
        );
        PRINT 'Created [YSA].[MedicalProviderReviews]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MedicalProviderReviews') AND [name] = N'UX_MedicalProviderReviews_ProviderPerson')
        CREATE UNIQUE NONCLUSTERED INDEX [UX_MedicalProviderReviews_ProviderPerson] ON [YSA].[MedicalProviderReviews] ([ProviderId], [PersonId]) WHERE [IsActive] = 1;

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add the mission papers: medical providers, practices, papers, forms and reviews', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
