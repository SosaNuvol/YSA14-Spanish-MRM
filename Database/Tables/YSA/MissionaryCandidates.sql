/*
Object Type: Table
Schema: YSA
Name: MissionaryCandidates
Description: The future missionaries board.
Dependencies: YSA.Members
Author: Andres Sosa (with Claude)
Created: 2026-11-30 (20261130_1610_AddYSA_Boards)
Modified: 2026-11-30
*/

CREATE TABLE [YSA].[MissionaryCandidates]
(
    [MissionaryCandidateID] [int] IDENTITY(1,1) NOT NULL,
    [MemberId] [int] NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    [PersonName] [nvarchar](200) NULL,
    -- interested, preparing, papers (in progress), submitted, called, endowed, field.
    [Stage] [varchar](10) NOT NULL CONSTRAINT [DF_MissionaryCandidates_Stage] DEFAULT ('interested'),
    [Mission] [nvarchar](150) NULL,
    -- Who is helping them prepare.
    [Helper] [nvarchar](150) NULL,
    [TargetDate] [date] NULL,
    [IsDone] [bit] NOT NULL CONSTRAINT [DF_MissionaryCandidates_IsDone] DEFAULT ((0)),
    [DoneDate] [date] NULL,
    [Notes] [nvarchar](2000) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MissionaryCandidates_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MissionaryCandidates_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MissionaryCandidates_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MissionaryCandidates_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MissionaryCandidates_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MissionaryCandidates_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MissionaryCandidates_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_MissionaryCandidates] PRIMARY KEY CLUSTERED ([MissionaryCandidateID] ASC),
    CONSTRAINT [FK_MissionaryCandidates_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
    CONSTRAINT [UQ_MissionaryCandidates_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [CK_MissionaryCandidates_Stage] CHECK ([Stage] IN ('interested', 'preparing', 'papers', 'submitted', 'called', 'endowed', 'field')),
    CONSTRAINT [CK_MissionaryCandidates_Person] CHECK ([MemberId] IS NOT NULL OR [PersonName] IS NOT NULL)
);
GO
CREATE NONCLUSTERED INDEX [IX_MissionaryCandidates_MemberId] ON [YSA].[MissionaryCandidates] ([MemberId]) WHERE [MemberId] IS NOT NULL;
GO
