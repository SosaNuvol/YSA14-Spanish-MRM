/*
Migration: 20261225_1600_AddYSA_BishopricMessages
Author: Andres Sosa (with Claude)
Date: 2026-12-25
Description: Bishopric messages: messages the bishopric writes to the whole ward (a Christmas message, an Easter
  message, a thought for the week) and keeps in the app.
  YSA.BishopricMessages - a title and a body written in Markdown (headings, bold, italics, lists, links, emoji),
                          an optional signature, and a status: draft (only the bishopric sees it) or published (every
                          signed-in member reads it in the Mensajes tab, and anyone with its link reads it at
                          /mensaje/{ShareKey}, which is what WhatsApp and text messages show as a preview card).
                          ShareKey is the link's random key: it says nothing about the row and can be replaced to
                          turn an old link off. SentVia and SentDate say how the bishopric last sent it (whatsapp,
                          sms, email: the page opens the bishopric's own WhatsApp, Messages or mail app; nothing is
                          sent from the server). Proxy prefix YSBM.
Dependencies:
  20261130_1600_CreateYSA_Schema (schema YSA)
Rollback:
  DROP TABLE [YSA].[BishopricMessages];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261225_1600_AddYSA_BishopricMessages';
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261225_1600_AddYSA_BishopricMessages';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF SCHEMA_ID(N'YSA') IS NULL
        THROW 50001, 'Bishopric messages need the YSA schema (20261130_1600_CreateYSA_Schema).', 1;

    IF OBJECT_ID(N'YSA.BishopricMessages', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[BishopricMessages]
        (
            [BishopricMessageID] [int] IDENTITY(1,1) NOT NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            -- The key in the message's public link (/mensaje/{ShareKey}). Random; replacing it turns the old link off.
            [ShareKey] [uniqueidentifier] NOT NULL CONSTRAINT [DF_BishopricMessages_ShareKey] DEFAULT (NEWID()),
            -- "Mensaje de Navidad", "Mensaje de Pascua", ...: the preview card's title.
            [Title] [nvarchar](200) NOT NULL,
            -- Markdown: # headings, **bold**, *italics*, lists, quotes, [text](https://...) links and emoji. Never HTML.
            [Body] [nvarchar](max) NOT NULL,
            -- Who signs it ("El obispado", "Obispo ..."). NULL: the page signs it "El obispado del Barrio YSA 14".
            [Signature] [nvarchar](150) NULL,
            -- draft (the bishopric only) or published (the ward reads it, and its link works).
            [Status] [varchar](10) NOT NULL CONSTRAINT [DF_BishopricMessages_Status] DEFAULT ('draft'),
            [PublishedDate] [datetimeoffset](7) NULL,
            [PublishedBy] [nvarchar](254) NULL,
            -- How it was last sent: a comma list of whatsapp, sms, email; and when.
            [SentVia] [varchar](30) NULL,
            [SentDate] [datetimeoffset](7) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_BishopricMessages_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_BishopricMessages_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_BishopricMessages_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_BishopricMessages_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_BishopricMessages_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_BishopricMessages_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_BishopricMessages_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_BishopricMessages] PRIMARY KEY CLUSTERED ([BishopricMessageID] ASC),
            CONSTRAINT [UQ_BishopricMessages_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [UQ_BishopricMessages_ShareKey] UNIQUE ([ShareKey]),
            CONSTRAINT [CK_BishopricMessages_Status] CHECK ([Status] IN ('draft', 'published')),
            CONSTRAINT [CK_BishopricMessages_Published] CHECK ([Status] = 'draft' OR [PublishedDate] IS NOT NULL)
        );
        PRINT 'Created [YSA].[BishopricMessages]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.BishopricMessages') AND [name] = N'IX_BishopricMessages_Published')
        CREATE NONCLUSTERED INDEX [IX_BishopricMessages_Published] ON [YSA].[BishopricMessages] ([Status], [PublishedDate] DESC)
            WHERE [IsActive] = 1;

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add YSA.BishopricMessages (the bishopric''s messages to the ward)', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
