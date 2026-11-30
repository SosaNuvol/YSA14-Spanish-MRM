/*
Migration: 20261130_1600_CreateYSA_Schema
Author: Andres Sosa (with Claude)
Date: 2026-11-30
Description: Creates the YSA schema (bishopric tool for the Orem YSA 14th Ward) and its core tables:
  YSA.AppUsers       - emails that can sign in and their role (Admin or Member).
  YSA.Organizations  - ward organizations; seeded with the ten codes the page uses.
  YSA.Photos         - member photos as varbinary(max) with a SHA-256 hash.
  YSA.Members        - the ward roster, with ExternalSource/ExternalId for imports.
Dependencies:
  00000000_0000_CreateSchemaVersionTable (dbo.SchemaVersion)
Rollback:
  DROP TABLE [YSA].[Members];
  DROP TABLE [YSA].[Photos];
  DROP TABLE [YSA].[Organizations];
  DROP TABLE [YSA].[AppUsers];
  DROP SCHEMA [YSA];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261130_1600_CreateYSA_Schema';
Expected impact: a new schema with four new tables; ten Organizations rows. No existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261130_1600_CreateYSA_Schema';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF SCHEMA_ID(N'YSA') IS NULL
    BEGIN
        EXEC (N'CREATE SCHEMA [YSA] AUTHORIZATION [dbo]');
        PRINT 'Created schema [YSA]';
    END;

    IF OBJECT_ID(N'YSA.AppUsers', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[AppUsers]
        (
            [AppUserID] [int] IDENTITY(1,1) NOT NULL,
            -- Stable id for this person, written to CreatedById/ModifiedById by the API.
            [UserKey] [uniqueidentifier] NOT NULL CONSTRAINT [DF_AppUsers_UserKey] DEFAULT (NEWID()),
            -- Lower-case email as Cloudflare Access reports it.
            [Email] [nvarchar](254) NOT NULL,
            [DisplayName] [nvarchar](150) NULL,
            -- Admin (bishopric, clerks: read and edit everything) or Member (ward directory only).
            [Role] [varchar](10) NOT NULL CONSTRAINT [DF_AppUsers_Role] DEFAULT ('Member'),
            [LastSignInDate] [datetimeoffset](7) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_AppUsers_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_AppUsers_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppUsers_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AppUsers_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppUsers_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AppUsers_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppUsers_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_AppUsers] PRIMARY KEY CLUSTERED ([AppUserID] ASC),
            CONSTRAINT [UQ_AppUsers_Email] UNIQUE ([Email]),
            CONSTRAINT [UQ_AppUsers_UserKey] UNIQUE ([UserKey]),
            CONSTRAINT [CK_AppUsers_Role] CHECK ([Role] IN ('Admin', 'Member')),
            CONSTRAINT [CK_AppUsers_Email] CHECK ([Email] LIKE N'%_@_%')
        );
        PRINT 'Created [YSA].[AppUsers]';
    END;

    IF OBJECT_ID(N'YSA.Organizations', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[Organizations]
        (
            [OrganizationID] [int] IDENTITY(1,1) NOT NULL,
            -- Stable key used by the page: bishopric, clerks, eq, rs, ss, mission, temple, activities, music, other.
            [Code] [varchar](20) NOT NULL,
            [NameEs] [nvarchar](100) NOT NULL,
            [NameEn] [nvarchar](100) NOT NULL,
            [SortOrder] [int] NOT NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_Organizations_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_Organizations_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Organizations_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Organizations_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Organizations_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Organizations_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Organizations_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_Organizations] PRIMARY KEY CLUSTERED ([OrganizationID] ASC),
            CONSTRAINT [UQ_Organizations_Code] UNIQUE ([Code])
        );
        PRINT 'Created [YSA].[Organizations]';
    END;

    IF OBJECT_ID(N'YSA.Photos', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[Photos]
        (
            [PhotoID] [int] IDENTITY(1,1) NOT NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            [ContentType] [varchar](50) NOT NULL,
            [SizeBytes] [int] NOT NULL,
            -- Lower-case hex SHA-256 of Content.
            [Sha256] [char](64) NOT NULL,
            [Content] [varbinary](max) NOT NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_Photos_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_Photos_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Photos_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Photos_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Photos_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Photos_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Photos_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_Photos] PRIMARY KEY CLUSTERED ([PhotoID] ASC),
            CONSTRAINT [UQ_Photos_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_Photos_ContentType] CHECK ([ContentType] IN ('image/jpeg', 'image/png', 'image/webp', 'image/gif')),
            CONSTRAINT [CK_Photos_SizeBytes] CHECK ([SizeBytes] > 0 AND [SizeBytes] <= 5242880)
        );
        PRINT 'Created [YSA].[Photos]';
    END;

    IF OBJECT_ID(N'YSA.Members', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[Members]
        (
            [MemberID] [int] IDENTITY(1,1) NOT NULL,
            [PhotoId] [int] NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            -- Where the row came from (for example ROSTER) and its id there. An id requires a source.
            [ExternalSource] [varchar](20) NULL,
            [ExternalId] [nvarchar](100) NULL,
            [GivenNames] [nvarchar](100) NOT NULL,
            [Surnames] [nvarchar](100) NOT NULL,
            [PreferredName] [nvarchar](100) NULL,
            [Gender] [nvarchar](20) NULL,
            [Age] [tinyint] NULL,
            -- Phone as the person typed it (any format).
            [Phone] [nvarchar](30) NULL,
            -- The same number normalized to E.164 (+18015551234) when the API could parse it; used for tel: links.
            [PhoneE164] [varchar](16) NULL,
            [Email] [nvarchar](254) NULL,
            [Notes] [nvarchar](2000) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_Members_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_Members_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Members_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Members_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Members_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Members_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Members_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_Members] PRIMARY KEY CLUSTERED ([MemberID] ASC),
            CONSTRAINT [FK_Members_Photos] FOREIGN KEY ([PhotoId]) REFERENCES [YSA].[Photos] ([PhotoID]),
            CONSTRAINT [UQ_Members_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_Members_ExternalSource] CHECK ([ExternalId] IS NULL OR [ExternalSource] IS NOT NULL),
            CONSTRAINT [CK_Members_PhoneE164] CHECK ([PhoneE164] IS NULL OR [PhoneE164] LIKE '+[1-9]%'),
            CONSTRAINT [CK_Members_Age] CHECK ([Age] IS NULL OR [Age] <= 120)
        );
        PRINT 'Created [YSA].[Members]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Members') AND [name] = N'UQ_Members_External')
        CREATE UNIQUE NONCLUSTERED INDEX [UQ_Members_External] ON [YSA].[Members] ([ExternalSource], [ExternalId]) WHERE [ExternalId] IS NOT NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Members') AND [name] = N'IX_Members_PhotoId')
        CREATE NONCLUSTERED INDEX [IX_Members_PhotoId] ON [YSA].[Members] ([PhotoId]) WHERE [PhotoId] IS NOT NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Members') AND [name] = N'IX_Members_Surnames')
        CREATE NONCLUSTERED INDEX [IX_Members_Surnames] ON [YSA].[Members] ([Surnames], [GivenNames]) WHERE [IsActive] = 1;

    -- Seed the organizations (safe to rerun: only missing codes are added).
    INSERT INTO [YSA].[Organizations] ([Code], [NameEs], [NameEn], [SortOrder])
    SELECT v.[Code], v.[NameEs], v.[NameEn], v.[SortOrder]
    FROM (VALUES
        ('bishopric', N'Obispado', N'Bishopric', 10),
        ('clerks', N'Secretarios', N'Clerks', 20),
        ('eq', N'Cuórum de élderes', N'Elders quorum', 30),
        ('rs', N'Sociedad de Socorro', N'Relief Society', 40),
        ('ss', N'Escuela Dominical', N'Sunday School', 50),
        ('mission', N'Obra misional', N'Missionary work', 60),
        ('temple', N'Templo e historia familiar', N'Temple and family history', 70),
        ('activities', N'Actividades', N'Activities', 80),
        ('music', N'Música', N'Music', 90),
        ('other', N'Otros', N'Other', 100)
    ) AS v ([Code], [NameEs], [NameEn], [SortOrder])
    WHERE NOT EXISTS (SELECT 1 FROM [YSA].[Organizations] o WHERE o.[Code] = v.[Code]);

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Create YSA schema: AppUsers, Organizations (seeded), Photos, Members', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
