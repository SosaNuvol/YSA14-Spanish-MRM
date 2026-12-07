/*
Object Type: Table
Schema: YSA
Name: TalkTopics
Description: Talk topics the bishopric assigns to sacrament meeting talks (YSA.Talks.TalkTopicId): a title and a
  longer description, plain text with links. The page shows the links as clickable links and never renders the
  description as HTML. Admins only.
Dependencies: none
Author: Andres Sosa (with Claude)
Created: 2026-12-07 (20261207_0900_AddYSA_TalkTopics)
Modified: 2026-12-07
*/

CREATE TABLE [YSA].[TalkTopics]
(
    [TalkTopicID] [int] IDENTITY(1,1) NOT NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    [Title] [nvarchar](200) NOT NULL,
    -- Plain text, with line breaks and links (http/https). The page shows the links as clickable links.
    [Description] [nvarchar](4000) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_TalkTopics_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_TalkTopics_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_TalkTopics_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_TalkTopics_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_TalkTopics_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_TalkTopics_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_TalkTopics_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_TalkTopics] PRIMARY KEY CLUSTERED ([TalkTopicID] ASC),
    CONSTRAINT [UQ_TalkTopics_Proxy] UNIQUE ([Proxy])
);
GO
