/*
Object Type: Table
Schema: YSA
Name: BishopricMessages
Description: Messages the bishopric writes to the whole ward (Mensajes tab). A title and a Markdown body (never
  rendered as HTML: the page escapes it and builds only headings, paragraphs, lists, quotes, bold, italics and
  http(s) links). Drafts are the bishopric's (SuperAdmin) only; published messages are read by every signed-in
  member and by anyone with the message's link (/mensaje/{ShareKey}). Nothing is sent from the server: the page opens
  the bishopric's own WhatsApp, Messages or mail app, and SentVia/SentDate record that it was sent.
Dependencies: none
Author: Andres Sosa (with Claude)
Created: 2026-12-25 (20261225_1600_AddYSA_BishopricMessages)
Modified: 2026-12-25 (20261225_1800_AlterYSA_BishopricMessagesEnglish: TitleEn, BodyEn)
*/

CREATE TABLE [YSA].[BishopricMessages]
(
    [BishopricMessageID] [int] IDENTITY(1,1) NOT NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    [ShareKey] [uniqueidentifier] NOT NULL CONSTRAINT [DF_BishopricMessages_ShareKey] DEFAULT (NEWID()),
    [Title] [nvarchar](200) NOT NULL,
    [Body] [nvarchar](max) NOT NULL,
    [Signature] [nvarchar](150) NULL,
    -- The optional English version (both or neither). Title and Body are the Spanish one.
    [TitleEn] [nvarchar](200) NULL,
    [BodyEn] [nvarchar](max) NULL,
    [Status] [varchar](10) NOT NULL CONSTRAINT [DF_BishopricMessages_Status] DEFAULT ('draft'),
    [PublishedDate] [datetimeoffset](7) NULL,
    [PublishedBy] [nvarchar](254) NULL,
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
    CONSTRAINT [CK_BishopricMessages_Published] CHECK ([Status] = 'draft' OR [PublishedDate] IS NOT NULL),
    CONSTRAINT [CK_BishopricMessages_English] CHECK (([TitleEn] IS NULL AND [BodyEn] IS NULL) OR ([TitleEn] IS NOT NULL AND [BodyEn] IS NOT NULL))
);
GO
