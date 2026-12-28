/*
Object Type: Table
Schema: YSA
Name: Callings
Description: The callings board: proposed callings and releases moving through their stages, and (when done) the callings people currently hold.
Dependencies: YSA.Members, YSA.Organizations, YSA.CallingNodes
Author: Andres Sosa (with Claude)
Created: 2026-11-30 (20261130_1610_AddYSA_Boards)
Modified: 2026-12-05 (20261205_0900_AddYSA_CallingNodes: CallingNodeId; OrganizationId NULL-able)
          2026-12-27 (20261227_1600_AlterYSA_CallingsNoReply: Stage noreply)
          2026-12-27 (20261227_1700_AddYSA_CallingHistory: IsUnresponsive, UnresponsiveDate)
*/

CREATE TABLE [YSA].[Callings]
(
    [CallingID] [int] IDENTITY(1,1) NOT NULL,
    [MemberId] [int] NULL,
    -- Only for callings from before the catalog (a hint for whoever reviews them); the tree decides otherwise.
    [OrganizationId] [int] NULL,
    -- The catalog calling (YSA.CallingNodes, a 'calling' node). NULL means it needs review.
    [CallingNodeId] [int] NULL,
    -- For a release: the calling being released.
    [LinkedCallingId] [int] NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    -- Name to show when the person is not in YSA.Members.
    [PersonName] [nvarchar](200) NULL,
    [Position] [nvarchar](150) NOT NULL,
    -- call (extend a calling) or release.
    [Kind] [varchar](10) NOT NULL CONSTRAINT [DF_Callings_Kind] DEFAULT ('call'),
    -- proposed, approved (to extend), extended, accepted, sustained, setapart; noreply (Sin respuesta: can't reach them, or no answer).
    [Stage] [varchar](10) NOT NULL CONSTRAINT [DF_Callings_Stage] DEFAULT ('proposed'),
    [ExtendedBy] [nvarchar](150) NULL,
    [TargetDate] [date] NULL,
    -- When the person started serving (set when a call is done).
    [SinceDate] [date] NULL,
    [IsDone] [bit] NOT NULL CONSTRAINT [DF_Callings_IsDone] DEFAULT ((0)),
    [DoneDate] [date] NULL,
    [IsReleased] [bit] NOT NULL CONSTRAINT [DF_Callings_IsReleased] DEFAULT ((0)),
    [ReleasedDate] [date] NULL,
    -- A release for this calling is in progress on the board.
    [IsReleasePending] [bit] NOT NULL CONSTRAINT [DF_Callings_IsReleasePending] DEFAULT ((0)),
    [Notes] [nvarchar](2000) NULL,
    -- Marked "Sin respuesta" on its card (we can not reach them, or no answer), while it stays in its stage.
    [IsUnresponsive] [bit] NOT NULL CONSTRAINT [DF_Callings_IsUnresponsive] DEFAULT ((0)),
    -- When it was marked.
    [UnresponsiveDate] [date] NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_Callings_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_Callings_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Callings_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Callings_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Callings_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Callings_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Callings_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_Callings] PRIMARY KEY CLUSTERED ([CallingID] ASC),
    CONSTRAINT [FK_Callings_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
    CONSTRAINT [FK_Callings_Organizations] FOREIGN KEY ([OrganizationId]) REFERENCES [YSA].[Organizations] ([OrganizationID]),
    CONSTRAINT [FK_Callings_CallingNodes] FOREIGN KEY ([CallingNodeId]) REFERENCES [YSA].[CallingNodes] ([CallingNodeID]),
    CONSTRAINT [FK_Callings_Callings] FOREIGN KEY ([LinkedCallingId]) REFERENCES [YSA].[Callings] ([CallingID]),
    CONSTRAINT [UQ_Callings_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [CK_Callings_Kind] CHECK ([Kind] IN ('call', 'release')),
    CONSTRAINT [CK_Callings_Stage] CHECK ([Stage] IN ('proposed', 'approved', 'extended', 'accepted', 'sustained', 'setapart', 'noreply')),
    CONSTRAINT [CK_Callings_LinkedCallingId] CHECK ([LinkedCallingId] IS NULL OR [Kind] = 'release'),
    CONSTRAINT [CK_Callings_Placement] CHECK ([CallingNodeId] IS NOT NULL OR [OrganizationId] IS NOT NULL),
    CONSTRAINT [CK_Callings_Person] CHECK ([MemberId] IS NOT NULL OR [PersonName] IS NOT NULL)
);
GO
CREATE NONCLUSTERED INDEX [IX_Callings_MemberId] ON [YSA].[Callings] ([MemberId]) WHERE [MemberId] IS NOT NULL;
GO
CREATE NONCLUSTERED INDEX [IX_Callings_OrganizationId] ON [YSA].[Callings] ([OrganizationId]);
GO
CREATE NONCLUSTERED INDEX [IX_Callings_CallingNodeId] ON [YSA].[Callings] ([CallingNodeId]) WHERE [CallingNodeId] IS NOT NULL;
GO
CREATE NONCLUSTERED INDEX [IX_Callings_LinkedCallingId] ON [YSA].[Callings] ([LinkedCallingId]) WHERE [LinkedCallingId] IS NOT NULL;
GO
CREATE NONCLUSTERED INDEX [IX_Callings_Directory] ON [YSA].[Callings] ([OrganizationId], [MemberId]) INCLUDE ([Position], [SinceDate], [PersonName]) WHERE [IsActive] = 1 AND [Kind] = 'call' AND [IsDone] = 1 AND [IsReleased] = 0;
GO
