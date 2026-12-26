/*
Object Type: Table
Schema: YSA
Name: RosterSyncs
Description: One row per roster sync that changed YSA.Members (Import-Roster.ps1, Import-LcrReports.ps1; never -WhatIf): source, files, who ran it and the counts.
Dependencies: none
Author: Andres Sosa (with Claude)
Created: 2026-12-26 (20261226_1600_AddYSA_RosterSyncs)
*/

CREATE TABLE [YSA].[RosterSyncs]
(
    [RosterSyncID] [int] IDENTITY(1,1) NOT NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    -- Where the rows came from: ROSTER (a roster JSON) or LCR (LCR custom reports).
    [Source] [varchar](20) NOT NULL,
    -- The report files' names (no folders), comma separated.
    [Files] [nvarchar](500) NULL,
    -- Who ran it (the Windows account of the script).
    [RunBy] [nvarchar](254) NULL,
    [RowsInFile] [int] NOT NULL,
    [Inserted] [int] NOT NULL,
    [Updated] [int] NOT NULL,
    [ContactsFilled] [int] NOT NULL,
    [Unchanged] [int] NOT NULL,
    [NotInFile] [int] NOT NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_RosterSyncs_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_RosterSyncs_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_RosterSyncs_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_RosterSyncs_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_RosterSyncs_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_RosterSyncs_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_RosterSyncs_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_RosterSyncs] PRIMARY KEY CLUSTERED ([RosterSyncID] ASC),
    CONSTRAINT [UQ_RosterSyncs_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [CK_RosterSyncs_Counts] CHECK ([RowsInFile] >= 0 AND [Inserted] >= 0 AND [Updated] >= 0
        AND [ContactsFilled] >= 0 AND [Unchanged] >= 0 AND [NotInFile] >= 0)
);
GO
