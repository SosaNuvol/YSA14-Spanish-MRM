/*
Object Type: Table
Schema: YSA
Name: AgendaItems
Description: Topics on an agenda, in order.
Dependencies: YSA.Agendas
Author: Andres Sosa (with Claude)
Created: 2026-11-30 (20261130_1620_AddYSA_Agendas)
Modified: 2026-11-30
*/

CREATE TABLE [YSA].[AgendaItems]
(
    [AgendaItemID] [int] IDENTITY(1,1) NOT NULL,
    [AgendaId] [int] NOT NULL,
    [SortOrder] [int] NOT NULL,
    [Title] [nvarchar](300) NOT NULL,
    [Notes] [nvarchar](4000) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_AgendaItems_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_AgendaItems_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AgendaItems_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AgendaItems_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AgendaItems_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AgendaItems_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AgendaItems_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_AgendaItems] PRIMARY KEY CLUSTERED ([AgendaItemID] ASC),
    CONSTRAINT [FK_AgendaItems_Agendas] FOREIGN KEY ([AgendaId]) REFERENCES [YSA].[Agendas] ([AgendaID])
);
GO
CREATE NONCLUSTERED INDEX [IX_AgendaItems_AgendaId] ON [YSA].[AgendaItems] ([AgendaId], [SortOrder]);
GO
