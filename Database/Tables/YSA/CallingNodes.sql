/*
Object Type: Table
Schema: YSA
Name: CallingNodes
Description: The calling catalog as one tree. A node is a group (top-level groups are the organizations) or a calling
  (always a leaf), with ES/EN names, sort order among siblings, active flag and, for a calling, Seats (how many can
  hold it at once). Code is the stable key the page uses. Nothing is deleted; admins deactivate.
Dependencies: None
Author: Andres Sosa (with Claude)
Created: 2026-12-05 (20261205_0900_AddYSA_CallingNodes)
Modified: 2026-12-05
*/

CREATE TABLE [YSA].[CallingNodes]
(
    [CallingNodeID] [int] IDENTITY(1,1) NOT NULL,
    -- The group this node sits in. NULL for a top-level group (an organization).
    [ParentId] [int] NULL,
    -- Stable key used by the page.
    [Code] [varchar](40) NOT NULL,
    -- group or calling. A calling is always a leaf.
    [NodeType] [varchar](10) NOT NULL,
    [NameEs] [nvarchar](150) NOT NULL,
    [NameEn] [nvarchar](150) NOT NULL,
    -- Order among its siblings.
    [SortOrder] [int] NOT NULL CONSTRAINT [DF_CallingNodes_SortOrder] DEFAULT ((0)),
    -- Callings only: how many people can hold it at once.
    [Seats] [int] NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_CallingNodes_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_CallingNodes_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_CallingNodes_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_CallingNodes_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_CallingNodes_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_CallingNodes_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_CallingNodes_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_CallingNodes] PRIMARY KEY CLUSTERED ([CallingNodeID] ASC),
    CONSTRAINT [FK_CallingNodes_CallingNodes] FOREIGN KEY ([ParentId]) REFERENCES [YSA].[CallingNodes] ([CallingNodeID]),
    CONSTRAINT [UQ_CallingNodes_Code] UNIQUE ([Code]),
    CONSTRAINT [CK_CallingNodes_NodeType] CHECK ([NodeType] IN ('group', 'calling')),
    CONSTRAINT [CK_CallingNodes_Seats] CHECK (([NodeType] = 'calling' AND [Seats] BETWEEN 1 AND 50) OR ([NodeType] = 'group' AND [Seats] IS NULL)),
    CONSTRAINT [CK_CallingNodes_CallingHasParent] CHECK ([NodeType] = 'group' OR [ParentId] IS NOT NULL)
);
GO
CREATE NONCLUSTERED INDEX [IX_CallingNodes_ParentId] ON [YSA].[CallingNodes] ([ParentId], [SortOrder]);
GO
