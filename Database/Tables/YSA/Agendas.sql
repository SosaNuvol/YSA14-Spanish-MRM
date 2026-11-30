/*
Object Type: Table
Schema: YSA
Name: Agendas
Description: Bishopric meeting and ward council agendas (aggregate root of AgendaItems and AgendaActions).
Dependencies: None
Author: Andres Sosa (with Claude)
Created: 2026-11-30 (20261130_1620_AddYSA_Agendas)
Modified: 2026-11-30
*/

CREATE TABLE [YSA].[Agendas]
(
    [AgendaID] [int] IDENTITY(1,1) NOT NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    -- bishopric (bishopric meeting) or council (ward council).
    [MeetingType] [varchar](10) NOT NULL,
    [MeetingDate] [date] NOT NULL,
    [Presiding] [nvarchar](150) NULL,
    [Conducting] [nvarchar](150) NULL,
    [Attending] [nvarchar](500) NULL,
    [OpeningPrayer] [nvarchar](150) NULL,
    [ClosingPrayer] [nvarchar](150) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_Agendas_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_Agendas_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Agendas_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Agendas_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Agendas_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Agendas_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Agendas_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_Agendas] PRIMARY KEY CLUSTERED ([AgendaID] ASC),
    CONSTRAINT [UQ_Agendas_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [CK_Agendas_MeetingType] CHECK ([MeetingType] IN ('bishopric', 'council'))
);
GO
CREATE NONCLUSTERED INDEX [IX_Agendas_MeetingDate] ON [YSA].[Agendas] ([MeetingDate] DESC) WHERE [IsActive] = 1;
GO
