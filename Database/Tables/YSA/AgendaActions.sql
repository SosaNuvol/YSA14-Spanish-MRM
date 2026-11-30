/*
Object Type: Table
Schema: YSA
Name: AgendaActions
Description: Assignments made in a meeting; open ones carry over to the next agenda of the same type.
Dependencies: YSA.Agendas
Author: Andres Sosa (with Claude)
Created: 2026-11-30 (20261130_1620_AddYSA_Agendas)
Modified: 2026-11-30
*/

CREATE TABLE [YSA].[AgendaActions]
(
    [AgendaActionID] [int] IDENTITY(1,1) NOT NULL,
    [AgendaId] [int] NOT NULL,
    [SortOrder] [int] NOT NULL,
    [Task] [nvarchar](300) NOT NULL,
    [AssignedTo] [nvarchar](150) NULL,
    [IsDone] [bit] NOT NULL CONSTRAINT [DF_AgendaActions_IsDone] DEFAULT ((0)),
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_AgendaActions_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_AgendaActions_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AgendaActions_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AgendaActions_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AgendaActions_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AgendaActions_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AgendaActions_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_AgendaActions] PRIMARY KEY CLUSTERED ([AgendaActionID] ASC),
    CONSTRAINT [FK_AgendaActions_Agendas] FOREIGN KEY ([AgendaId]) REFERENCES [YSA].[Agendas] ([AgendaID])
);
GO
CREATE NONCLUSTERED INDEX [IX_AgendaActions_AgendaId] ON [YSA].[AgendaActions] ([AgendaId], [SortOrder]);
GO
