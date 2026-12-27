/*
Object Type: Table
Schema: YSA
Name: CallingHistory
Description: What happened to each calling card and who did it: created, moved to another stage, flagged or unflagged
  as unresponsive (Sin respuesta), completed, released, reopened, deleted. The API writes it on every save.
Dependencies: YSA.Callings
Author: Andres Sosa (with Claude)
Created: 2026-12-27 (20261227_1700_AddYSA_CallingHistory)
Modified: 2026-12-27
*/

CREATE TABLE [YSA].[CallingHistory]
(
    [CallingHistoryID] [int] IDENTITY(1,1) NOT NULL,
    [CallingId] [int] NOT NULL,
    -- created, stage (moved to another column), flagged / unflagged (Sin respuesta), completed, released,
    -- reopened (taken back from done), deleted.
    [Action] [varchar](12) NOT NULL,
    -- The stage before and after (YSA.Callings.Stage values). For created, only ToStage.
    [FromStage] [varchar](10) NULL,
    [ToStage] [varchar](10) NULL,
    -- Who did it, as they signed in. CreatedById is their YSA.AppUsers.UserKey when they have one.
    [ByEmail] [nvarchar](256) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_CallingHistory_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_CallingHistory_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_CallingHistory_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_CallingHistory_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_CallingHistory_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_CallingHistory_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_CallingHistory_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_CallingHistory] PRIMARY KEY CLUSTERED ([CallingHistoryID] ASC),
    CONSTRAINT [FK_CallingHistory_Callings] FOREIGN KEY ([CallingId]) REFERENCES [YSA].[Callings] ([CallingID]),
    CONSTRAINT [CK_CallingHistory_Action] CHECK ([Action] IN ('created', 'stage', 'flagged', 'unflagged', 'completed', 'released', 'reopened', 'deleted'))
);
GO
CREATE NONCLUSTERED INDEX [IX_CallingHistory_CallingId] ON [YSA].[CallingHistory] ([CallingId]) INCLUDE ([CreatedDate]);
GO
