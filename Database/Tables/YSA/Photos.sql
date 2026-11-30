/*
Object Type: Table
Schema: YSA
Name: Photos
Description: Member photos, resized in the browser to about 480px. Bytes are stored here (no file storage).
Dependencies: None
Author: Andres Sosa (with Claude)
Created: 2026-11-30 (20261130_1600_CreateYSA_Schema)
Modified: 2026-11-30
*/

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
GO
