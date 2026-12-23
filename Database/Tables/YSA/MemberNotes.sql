/*
Object Type: Table
Schema: YSA
Name: MemberNotes
Description: The bishop's private notes: a member's personal information (Kind profile, one per member), dated notes
  about a member (note), and notes from an appointment (appointment, one per appointment; the member comes from
  YSA.Appointments), and a member's goals (goals, one per member), which the member also reads (ShareEmail). Only people with YSA.AppUsers.CanReadNotes (and role SuperAdmin) read or write them.
Dependencies: YSA.Members, YSA.Appointments
Author: Andres Sosa (with Claude)
Created: 2026-12-08 (20261208_1500_AddYSA_MemberNotes)
Modified: 2026-12-11 (20261211_0900_AddYSA_MemberGoals: Kind goals, ShareEmail)
          2026-12-23 (20261223_0300_AddYSA_MemberNotesSource: SourceFile, SourceHash, SyncedBodyHash)
          2026-12-23 (20261223_1500_AddYSA_MemberFollowUps: Kind followup)
*/

CREATE TABLE [YSA].[MemberNotes]
(
    [MemberNoteID] [int] IDENTITY(1,1) NOT NULL,
    -- The member: required for a profile or a note; NULL for an appointment's notes (the member comes from the appointment).
    [MemberId] [int] NULL,
    -- The appointment, for the bishop's notes from it (Kind = appointment).
    [AppointmentId] [int] NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    -- profile: personal information (one per member); note: a dated note; appointment: notes from an appointment (one per appointment);
    -- goals: the member's goals (one per member), which the member reads too.
    -- followup: what the bishopric still has to do with the member (one per member); the bishop and the counselors.
    [Kind] [varchar](12) NOT NULL CONSTRAINT [DF_MemberNotes_Kind] DEFAULT ('note'),
    [NoteDate] [date] NOT NULL,
    -- Markdown. Never rendered as HTML.
    [Body] [nvarchar](max) NULL,
    -- Kind goals: the member's email when the bishop last saved them (from YSA.Members.Email). Only that signed-in email
    -- reads them, besides the bishop. Added by 20261211_0900_AddYSA_MemberGoals.
    [ShareEmail] [nvarchar](254) NULL,
    -- A note synced from a Markdown file by Database/Scripts/import/Sync-MemberNotes.ps1: the file's path relative to
    -- the notes folder (YYYYMM\YYYYMMDD\Name.md). NULL for notes written in the app, which the sync never touches.
    -- Added by 20261223_0300_AddYSA_MemberNotesSource.
    [SourceFile] [nvarchar](400) NULL,
    -- SHA2_256 of the file's text when the sync last read it (did the file change?).
    [SourceHash] [varbinary](32) NULL,
    -- SHA2_256 of Body as the sync last wrote it: an app edit since then (HASHBYTES(Body) differs) is never overwritten.
    [SyncedBodyHash] [varbinary](32) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MemberNotes_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MemberNotes_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MemberNotes_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MemberNotes_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MemberNotes_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MemberNotes_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MemberNotes_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_MemberNotes] PRIMARY KEY CLUSTERED ([MemberNoteID] ASC),
    CONSTRAINT [FK_MemberNotes_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
    CONSTRAINT [FK_MemberNotes_Appointments] FOREIGN KEY ([AppointmentId]) REFERENCES [YSA].[Appointments] ([AppointmentID]),
    CONSTRAINT [UQ_MemberNotes_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [CK_MemberNotes_Kind] CHECK (([Kind] IN ('profile', 'note', 'goals', 'followup') AND [MemberId] IS NOT NULL AND [AppointmentId] IS NULL)
        OR ([Kind] = 'appointment' AND [MemberId] IS NULL AND [AppointmentId] IS NOT NULL))
);
GO
CREATE UNIQUE NONCLUSTERED INDEX [UX_MemberNotes_Profile] ON [YSA].[MemberNotes] ([MemberId]) WHERE [Kind] = 'profile' AND [IsActive] = 1;
GO
CREATE UNIQUE NONCLUSTERED INDEX [UX_MemberNotes_Appointment] ON [YSA].[MemberNotes] ([AppointmentId]) WHERE [Kind] = 'appointment' AND [IsActive] = 1;
GO
CREATE UNIQUE NONCLUSTERED INDEX [UX_MemberNotes_Goals] ON [YSA].[MemberNotes] ([MemberId]) WHERE [Kind] = 'goals' AND [IsActive] = 1;
GO
CREATE UNIQUE NONCLUSTERED INDEX [UX_MemberNotes_FollowUp] ON [YSA].[MemberNotes] ([MemberId]) WHERE [Kind] = 'followup' AND [IsActive] = 1;
GO
CREATE NONCLUSTERED INDEX [IX_MemberNotes_ShareEmail] ON [YSA].[MemberNotes] ([ShareEmail]) WHERE [Kind] = 'goals' AND [IsActive] = 1 AND [ShareEmail] IS NOT NULL;
GO
CREATE NONCLUSTERED INDEX [IX_MemberNotes_MemberId] ON [YSA].[MemberNotes] ([MemberId], [NoteDate]) WHERE [IsActive] = 1 AND [MemberId] IS NOT NULL;
GO
CREATE UNIQUE NONCLUSTERED INDEX [UX_MemberNotes_SourceFile] ON [YSA].[MemberNotes] ([SourceFile]) WHERE [SourceFile] IS NOT NULL AND [IsActive] = 1;
GO
