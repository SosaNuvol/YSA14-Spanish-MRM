/*
Object Type: Table
Schema: YSA
Name: SyncChanges
Description: One change a sync made: a member or calling added, changed, released or deactivated, or a catalog calling
  added or renamed, with a label to show and the fields that changed.
Dependencies: YSA.SyncRuns
Author: Andres Sosa (with Claude)
Created: 2026-12-26 (20261226_1600_AddYSA_SyncHistory)
Modified: 2026-12-26
*/

CREATE TABLE [YSA].[SyncChanges]
(
    [SyncChangeID] [int] IDENTITY(1,1) NOT NULL,
    [SyncRunId] [int] NOT NULL,
    -- member, calling or catalog.
    [Entity] [varchar](10) NOT NULL,
    -- added, updated, completed (a board card marked done), released, deactivated, missing (an active member not in
    -- the file; left active), catalog (a catalog name changed).
    [Action] [varchar](12) NOT NULL,
    -- The proxy of the member or calling, or the catalog code, that changed.
    [TargetProxy] [varchar](100) NULL,
    -- What to show: the person, and the calling.
    [Label] [nvarchar](300) NOT NULL,
    -- Which fields changed, from what to what ("phone: (empty) -> 801...", "since: -> 2026-08-23").
    [Details] [nvarchar](2000) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_SyncChanges_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_SyncChanges_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SyncChanges_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_SyncChanges_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SyncChanges_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_SyncChanges_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SyncChanges_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_SyncChanges] PRIMARY KEY CLUSTERED ([SyncChangeID] ASC),
    CONSTRAINT [FK_SyncChanges_SyncRuns] FOREIGN KEY ([SyncRunId]) REFERENCES [YSA].[SyncRuns] ([SyncRunID]),
    CONSTRAINT [CK_SyncChanges_Entity] CHECK ([Entity] IN ('member', 'calling', 'catalog')),
    CONSTRAINT [CK_SyncChanges_Action] CHECK ([Action] IN ('added', 'updated', 'completed', 'released', 'deactivated', 'missing', 'catalog'))
);
GO
CREATE NONCLUSTERED INDEX [IX_SyncChanges_SyncRunId] ON [YSA].[SyncChanges] ([SyncRunId]) INCLUDE ([Action]);
GO
