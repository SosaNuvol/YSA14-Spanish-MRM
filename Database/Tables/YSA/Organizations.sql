/*
Object Type: Table
Schema: YSA
Name: Organizations
Description: Ward organizations that callings belong to (bishopric, Relief Society, ...). Seeded; Code is the stable key the page uses.
Dependencies: None
Author: Andres Sosa (with Claude)
Created: 2026-11-30 (20261130_1600_CreateYSA_Schema)
Modified: 2026-11-30
*/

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
GO
