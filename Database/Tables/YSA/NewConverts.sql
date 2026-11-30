/*
Object Type: Table
Schema: YSA
Name: NewConverts
Description: The new converts board (first year after baptism).
Dependencies: YSA.Members
Author: Andres Sosa (with Claude)
Created: 2026-11-30 (20261130_1610_AddYSA_Boards)
Modified: 2026-11-30
*/

CREATE TABLE [YSA].[NewConverts]
(
    [NewConvertID] [int] IDENTITY(1,1) NOT NULL,
    [MemberId] [int] NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    [PersonName] [nvarchar](200) NULL,
    -- baptized, confirmed, aaronic, limited (limited-use recommend), serving, melch, prep (temple preparation), endowed.
    [Stage] [varchar](10) NOT NULL CONSTRAINT [DF_NewConverts_Stage] DEFAULT ('baptized'),
    [BaptismDate] [date] NULL,
    -- Ministering brothers/sisters assigned.
    [Ministers] [nvarchar](200) NULL,
    [IsDone] [bit] NOT NULL CONSTRAINT [DF_NewConverts_IsDone] DEFAULT ((0)),
    [DoneDate] [date] NULL,
    [Notes] [nvarchar](2000) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_NewConverts_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_NewConverts_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_NewConverts_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_NewConverts_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_NewConverts_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_NewConverts_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_NewConverts_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_NewConverts] PRIMARY KEY CLUSTERED ([NewConvertID] ASC),
    CONSTRAINT [FK_NewConverts_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
    CONSTRAINT [UQ_NewConverts_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [CK_NewConverts_Stage] CHECK ([Stage] IN ('baptized', 'confirmed', 'aaronic', 'limited', 'serving', 'melch', 'prep', 'endowed')),
    CONSTRAINT [CK_NewConverts_Person] CHECK ([MemberId] IS NOT NULL OR [PersonName] IS NOT NULL)
);
GO
CREATE NONCLUSTERED INDEX [IX_NewConverts_MemberId] ON [YSA].[NewConverts] ([MemberId]) WHERE [MemberId] IS NOT NULL;
GO
