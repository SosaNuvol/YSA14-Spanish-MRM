/*
Object Type: Table
Schema: YSA
Name: AppointmentReasons
Description: Why a member comes to see the bishop (Entrevista para la recomendación del templo, Consejería,
  Declaración de diezmos...): a catalog kept in the page's Citas tab, like the calling catalog. ES/EN names, sort order,
  usual length in minutes, active flag. Code is the stable key. Nothing is deleted; it is deactivated.
Dependencies: None
Author: Andres Sosa (with Claude)
Created: 2026-12-07 (20261207_2300_AddYSA_Appointments)
Modified: 2026-12-08 (20261208_1700_AddYSA_AppointmentRequests)
*/

CREATE TABLE [YSA].[AppointmentReasons]
(
    [AppointmentReasonID] [int] IDENTITY(1,1) NOT NULL,
    -- Stable key the page uses (readable for the seeded ones, generated for the ones added in the page).
    [Code] [varchar](40) NOT NULL,
    [NameEs] [nvarchar](150) NOT NULL,
    [NameEn] [nvarchar](150) NOT NULL,
    -- Order in the reason list.
    [SortOrder] [int] NOT NULL CONSTRAINT [DF_AppointmentReasons_SortOrder] DEFAULT ((0)),
    -- How long an appointment for this reason usually takes; the page proposes it as the length.
    [Minutes] [int] NOT NULL CONSTRAINT [DF_AppointmentReasons_Minutes] DEFAULT ((15)),
    -- Members may pick it on the public page (/cita).
    [IsPublic] [bit] NOT NULL CONSTRAINT [DF_AppointmentReasons_IsPublic] DEFAULT ((1)),
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_AppointmentReasons_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_AppointmentReasons_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentReasons_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AppointmentReasons_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentReasons_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AppointmentReasons_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentReasons_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_AppointmentReasons] PRIMARY KEY CLUSTERED ([AppointmentReasonID] ASC),
    CONSTRAINT [UQ_AppointmentReasons_Code] UNIQUE ([Code]),
    CONSTRAINT [CK_AppointmentReasons_Minutes] CHECK ([Minutes] BETWEEN 5 AND 240)
);
GO
