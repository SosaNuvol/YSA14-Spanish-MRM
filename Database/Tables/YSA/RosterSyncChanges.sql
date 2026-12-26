/*
Object Type: Table
Schema: YSA
Name: RosterSyncChanges
Description: What a roster sync changed, one row per member and field: added, updated (old and new), filled (new) or missing (active, not in the file).
Dependencies: YSA.RosterSyncs, YSA.Members
Author: Andres Sosa (with Claude)
Created: 2026-12-26 (20261226_1600_AddYSA_RosterSyncs)
*/

CREATE TABLE [YSA].[RosterSyncChanges]
(
    [RosterSyncChangeID] [int] IDENTITY(1,1) NOT NULL,
    [RosterSyncId] [int] NOT NULL,
    [MemberId] [int] NOT NULL,
    -- added, updated, filled or missing (see the migration's description).
    [ChangeType] [varchar](10) NOT NULL,
    -- updated: GivenNames, Surnames, Gender, Age. filled: Phone, Email, PreferredName, BirthDate, Address.
    [FieldName] [varchar](30) NULL,
    [OldValue] [nvarchar](800) NULL,
    [NewValue] [nvarchar](800) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_RosterSyncChanges_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_RosterSyncChanges_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_RosterSyncChanges_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_RosterSyncChanges_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_RosterSyncChanges_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_RosterSyncChanges_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_RosterSyncChanges_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_RosterSyncChanges] PRIMARY KEY CLUSTERED ([RosterSyncChangeID] ASC),
    CONSTRAINT [FK_RosterSyncChanges_RosterSyncs] FOREIGN KEY ([RosterSyncId]) REFERENCES [YSA].[RosterSyncs] ([RosterSyncID]),
    CONSTRAINT [FK_RosterSyncChanges_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
    CONSTRAINT [CK_RosterSyncChanges_ChangeType] CHECK ([ChangeType] IN ('added', 'updated', 'filled', 'missing'))
);
GO
CREATE NONCLUSTERED INDEX [IX_RosterSyncChanges_RosterSyncId] ON [YSA].[RosterSyncChanges] ([RosterSyncId], [ChangeType]);
GO
CREATE NONCLUSTERED INDEX [IX_RosterSyncChanges_MemberId] ON [YSA].[RosterSyncChanges] ([MemberId]);
GO
