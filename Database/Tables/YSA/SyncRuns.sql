/*
Object Type: Table
Schema: YSA
Name: SyncRuns
Description: One sync with LCR or roster import: where it came from (Source), who ran it and when. Its changes are in
  YSA.SyncChanges. SuperAdmin and Admin read them in the Sincronizar con LCR screen (Llamamientos tab).
Dependencies: None
Author: Andres Sosa (with Claude)
Created: 2026-12-26 (20261226_1600_AddYSA_SyncHistory)
Modified: 2026-12-26
*/

CREATE TABLE [YSA].[SyncRuns]
(
    [SyncRunID] [int] IDENTITY(1,1) NOT NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    -- lcr-callings (the Sincronizar con LCR screen), lcr-members (Import-LcrReports.ps1), roster (Import-Roster.ps1).
    [Source] [varchar](20) NOT NULL,
    -- The signed-in email, or DOMAIN\user for a script.
    [RunBy] [nvarchar](254) NULL,
    [RunDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SyncRuns_RunDate] DEFAULT (SYSDATETIMEOFFSET()),
    -- Free text: the files a script loaded, how many rows LCR had, ...
    [Notes] [nvarchar](1000) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_SyncRuns_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_SyncRuns_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SyncRuns_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_SyncRuns_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SyncRuns_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_SyncRuns_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_SyncRuns_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_SyncRuns] PRIMARY KEY CLUSTERED ([SyncRunID] ASC),
    CONSTRAINT [UQ_SyncRuns_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [CK_SyncRuns_Source] CHECK ([Source] IN ('lcr-callings', 'lcr-members', 'roster'))
);
GO
CREATE NONCLUSTERED INDEX [IX_SyncRuns_RunDate] ON [YSA].[SyncRuns] ([RunDate] DESC) WHERE [IsActive] = 1;
GO
