/*
Migration: 20261205_0900_AddYSA_CallingNodes
Author: Andres Sosa (with Claude)
Date: 2026-12-05
Description: The calling catalog as one tree, because the ward has two elders quorums and two Relief Societies and
  every calling must belong to one of them, and the depth varies (Organization > Calling, or Organization > Group >
  Group > Calling, ...).
  YSA.CallingNodes        - one row per node: a group (top-level groups are the organizations) or a calling (always a
                            leaf). ParentId points at the group it sits in. ES/EN names, sort order among siblings,
                            active flag, and Seats for a calling (how many can hold it at once). Code is the stable
                            key the page uses (readable for the seeded ones, generated for the ones admins add).
  YSA.Callings.CallingNodeId - the catalog calling a row is for. NULL means "needs review": a calling from before the
                            catalog that could not be matched safely (which elders quorum? which Relief Society?).
  YSA.Callings.OrganizationId - now NULL-able: a calling with a CallingNodeId gets its organization from the tree.
                            Rows from before keep theirs as a hint for whoever reviews them.
  YSA.vwDirectory         - adds CallingNodeCode, so the directory groups by the calling's path.
  Existing callings are matched only when their text names exactly one catalog calling. Elders quorum and Relief
  Society callings, "Secretario auxiliar" (membership or finance?) and counselors without first/second are left for
  an admin to fix. Nothing is guessed. YSA.Organizations is not changed (it is kept for those older rows).
Dependencies:
  20261130_1610_AddYSA_Boards (YSA.Callings), 20261130_1630_AddYSA_vwDirectory
Rollback:
  (re-create vwDirectory from 20261130_1630_AddYSA_vwDirectory)
  ALTER TABLE [YSA].[Callings] DROP CONSTRAINT [CK_Callings_Placement];
  ALTER TABLE [YSA].[Callings] DROP CONSTRAINT [FK_Callings_CallingNodes];
  DROP INDEX [IX_Callings_CallingNodeId] ON [YSA].[Callings];
  ALTER TABLE [YSA].[Callings] DROP COLUMN [CallingNodeId];
  (OrganizationId can go back to NOT NULL only after every row has one)
  DROP TABLE [YSA].[CallingNodes];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261205_0900_AddYSA_CallingNodes';
Expected impact: one new seeded table, one new NULL column on YSA.Callings, OrganizationId becomes NULL-able (its two
  indexes are rebuilt the same), the directory view altered. Existing callings keep their text; matched ones get a
  CallingNodeId.
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
SET XACT_ABORT ON;
BEGIN TRANSACTION;
BEGIN TRY
    DECLARE @MigrationName NVARCHAR(255) = N'20261205_0900_AddYSA_CallingNodes';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.Callings', N'U') IS NULL
        THROW 50001, 'The calling catalog needs YSA.Callings (20261130_1610_AddYSA_Boards).', 1;

    ---------------------------------------------------------------------------------------------------------------
    -- The tree
    ---------------------------------------------------------------------------------------------------------------
    IF OBJECT_ID(N'YSA.CallingNodes', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[CallingNodes]
        (
            [CallingNodeID] [int] IDENTITY(1,1) NOT NULL,
            -- The group this node sits in. NULL for a top-level group (an organization).
            [ParentId] [int] NULL,
            -- Stable key used by the page.
            [Code] [varchar](40) NOT NULL,
            -- group or calling. A calling is always a leaf.
            [NodeType] [varchar](10) NOT NULL,
            [NameEs] [nvarchar](150) NOT NULL,
            [NameEn] [nvarchar](150) NOT NULL,
            -- Order among its siblings.
            [SortOrder] [int] NOT NULL CONSTRAINT [DF_CallingNodes_SortOrder] DEFAULT ((0)),
            -- Callings only: how many people can hold it at once.
            [Seats] [int] NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_CallingNodes_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_CallingNodes_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_CallingNodes_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_CallingNodes_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_CallingNodes_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_CallingNodes_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_CallingNodes_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_CallingNodes] PRIMARY KEY CLUSTERED ([CallingNodeID] ASC),
            CONSTRAINT [FK_CallingNodes_CallingNodes] FOREIGN KEY ([ParentId]) REFERENCES [YSA].[CallingNodes] ([CallingNodeID]),
            CONSTRAINT [UQ_CallingNodes_Code] UNIQUE ([Code]),
            CONSTRAINT [CK_CallingNodes_NodeType] CHECK ([NodeType] IN ('group', 'calling')),
            CONSTRAINT [CK_CallingNodes_Seats] CHECK (([NodeType] = 'calling' AND [Seats] BETWEEN 1 AND 50) OR ([NodeType] = 'group' AND [Seats] IS NULL)),
            CONSTRAINT [CK_CallingNodes_CallingHasParent] CHECK ([NodeType] = 'group' OR [ParentId] IS NOT NULL)
        );
        CREATE NONCLUSTERED INDEX [IX_CallingNodes_ParentId] ON [YSA].[CallingNodes] ([ParentId], [SortOrder]);
        PRINT 'Created [YSA].[CallingNodes]';
    END;

    ---------------------------------------------------------------------------------------------------------------
    -- YSA.Callings: CallingNodeId, and OrganizationId NULL-able (its indexes must be dropped to alter it)
    ---------------------------------------------------------------------------------------------------------------
    IF COL_LENGTH(N'YSA.Callings', N'CallingNodeId') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Callings] ADD [CallingNodeId] [int] NULL;
        PRINT 'Added [YSA].[Callings].[CallingNodeId]';
    END;

    IF EXISTS (SELECT 1 FROM sys.columns WHERE [object_id] = OBJECT_ID(N'YSA.Callings') AND [name] = N'OrganizationId' AND [is_nullable] = 0)
    BEGIN
        IF EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Callings') AND [name] = N'IX_Callings_OrganizationId')
            DROP INDEX [IX_Callings_OrganizationId] ON [YSA].[Callings];
        IF EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Callings') AND [name] = N'IX_Callings_Directory')
            DROP INDEX [IX_Callings_Directory] ON [YSA].[Callings];
        ALTER TABLE [YSA].[Callings] ALTER COLUMN [OrganizationId] [int] NULL;
        PRINT 'Made [YSA].[Callings].[OrganizationId] NULL-able';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Callings') AND [name] = N'IX_Callings_OrganizationId')
        CREATE NONCLUSTERED INDEX [IX_Callings_OrganizationId] ON [YSA].[Callings] ([OrganizationId]);
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Callings') AND [name] = N'IX_Callings_Directory')
        CREATE NONCLUSTERED INDEX [IX_Callings_Directory] ON [YSA].[Callings] ([OrganizationId], [MemberId]) INCLUDE ([Position], [SinceDate], [PersonName]) WHERE [IsActive] = 1 AND [Kind] = 'call' AND [IsDone] = 1 AND [IsReleased] = 0;

    -- Dynamic SQL from here on where YSA.Callings.CallingNodeId is used: it is added in this same batch.
    IF OBJECT_ID(N'YSA.FK_Callings_CallingNodes', N'F') IS NULL
        EXEC sys.sp_executesql N'ALTER TABLE [YSA].[Callings] ADD CONSTRAINT [FK_Callings_CallingNodes]
            FOREIGN KEY ([CallingNodeId]) REFERENCES [YSA].[CallingNodes] ([CallingNodeID]);';
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Callings') AND [name] = N'IX_Callings_CallingNodeId')
        EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_Callings_CallingNodeId] ON [YSA].[Callings] ([CallingNodeId]) WHERE [CallingNodeId] IS NOT NULL;';
    IF OBJECT_ID(N'YSA.CK_Callings_Placement', N'C') IS NULL
        EXEC sys.sp_executesql N'ALTER TABLE [YSA].[Callings] ADD CONSTRAINT [CK_Callings_Placement]
            CHECK ([CallingNodeId] IS NOT NULL OR [OrganizationId] IS NOT NULL);';

    ---------------------------------------------------------------------------------------------------------------
    -- Seed (safe to rerun: only missing codes are added; names an admin changed are kept)
    ---------------------------------------------------------------------------------------------------------------
    CREATE TABLE #Seed ([Seq] int IDENTITY(1,1), [ParentCode] varchar(40) NULL, [Code] varchar(40) NOT NULL, [NodeType] varchar(10) NOT NULL,
        [NameEs] nvarchar(150) NOT NULL, [NameEn] nvarchar(150) NOT NULL, [SortOrder] int NOT NULL, [Seats] int NULL);

    INSERT INTO #Seed ([ParentCode], [Code], [NodeType], [NameEs], [NameEn], [SortOrder], [Seats]) VALUES
        (NULL,        'bishopric',           'group',   N'Obispado',                                 N'Bishopric',                           10, NULL),
        ('bishopric', 'bishop',              'calling', N'Obispo',                                   N'Bishop',                              10, 1),
        ('bishopric', 'bishopric_c1',        'calling', N'Primer consejero del obispado',            N'Bishopric First Counselor',           20, 1),
        ('bishopric', 'bishopric_c2',        'calling', N'Segundo consejero del obispado',           N'Bishopric Second Counselor',          30, 1),
        ('bishopric', 'exec_secretary',      'calling', N'Secretario ejecutivo del barrio',          N'Ward Executive Secretary',            40, 1),
        ('bishopric', 'exec_secretary_asst', 'calling', N'Secretario ejecutivo auxiliar del barrio', N'Ward Assistant Executive Secretary',  50, 1),
        ('bishopric', 'clerk',               'calling', N'Secretario del barrio',                    N'Ward Clerk',                          60, 1),
        ('bishopric', 'clerk_membership',    'calling', N'Secretario auxiliar del barrio (membresía)', N'Ward Assistant Clerk--Membership', 70, 1),
        ('bishopric', 'clerk_finance',       'calling', N'Secretario auxiliar del barrio (finanzas)', N'Ward Assistant Clerk--Finance',     80, 1);

    -- The same tree in each elders quorum and each Relief Society.
    DECLARE @n int = 1, @eq varchar(5), @rs varchar(5), @num nvarchar(2);
    WHILE @n <= 2
    BEGIN
        SET @eq = 'eq' + CAST(@n AS varchar(1));
        SET @rs = 'rs' + CAST(@n AS varchar(1));
        SET @num = CAST(@n AS nvarchar(2));
        INSERT INTO #Seed ([ParentCode], [Code], [NodeType], [NameEs], [NameEn], [SortOrder], [Seats]) VALUES
            (NULL,                 @eq,                    'group',   N'Cuórum de élderes ' + @num,                N'Elders Quorum ' + @num,               20 + @n, NULL),
            (@eq,                  @eq + '_presidency',    'group',   N'Presidencia del cuórum de élderes',        N'Elders Quorum Presidency',            10, NULL),
            (@eq + '_presidency',  @eq + '_president',     'calling', N'Presidente del cuórum de élderes',         N'Elders Quorum President',             10, 1),
            (@eq + '_presidency',  @eq + '_counselor1',    'calling', N'Primer consejero del cuórum de élderes',   N'Elders Quorum First Counselor',       20, 1),
            (@eq + '_presidency',  @eq + '_counselor2',    'calling', N'Segundo consejero del cuórum de élderes',  N'Elders Quorum Second Counselor',      30, 1),
            (@eq + '_presidency',  @eq + '_secretary',     'calling', N'Secretario del cuórum de élderes',         N'Elders Quorum Secretary',             40, 1),
            (@eq,                  @eq + '_activities',    'group',   N'Actividades',                              N'Activities',                          20, NULL),
            (@eq + '_activities',  @eq + '_fhe',           'calling', N'Comité de Noche de Hogar',                 N'Family Home Evening Committee',       10, 1),
            (NULL,                 @rs,                    'group',   N'Sociedad de Socorro ' + @num,              N'Relief Society ' + @num,              30 + @n, NULL),
            (@rs,                  @rs + '_presidency',    'group',   N'Presidencia de la Sociedad de Socorro',    N'Relief Society Presidency',           10, NULL),
            (@rs + '_presidency',  @rs + '_president',     'calling', N'Presidenta de la Sociedad de Socorro',     N'Relief Society President',            10, 1),
            (@rs + '_presidency',  @rs + '_counselor1',    'calling', N'Primera consejera de la Sociedad de Socorro', N'Relief Society First Counselor',   20, 1),
            (@rs + '_presidency',  @rs + '_counselor2',    'calling', N'Segunda consejera de la Sociedad de Socorro', N'Relief Society Second Counselor',  30, 1),
            (@rs + '_presidency',  @rs + '_secretary',     'calling', N'Secretaria de la Sociedad de Socorro',     N'Relief Society Secretary',            40, 1),
            (@rs,                  @rs + '_ministering',   'group',   N'Ministración',                             N'Ministering',                         20, NULL),
            (@rs + '_ministering', @rs + '_min_secretary', 'calling', N'Secretaria de ministración de la Sociedad de Socorro', N'Relief Society Ministering Secretary', 10, 1),
            (@rs,                  @rs + '_activities',    'group',   N'Actividades',                              N'Activities',                          30, NULL),
            (@rs + '_activities',  @rs + '_activity',      'calling', N'Miembro del comité de actividades de la Sociedad de Socorro', N'Relief Society Activity Committee Member', 10, 2);
        SET @n += 1;
    END;

    -- The other organizations, callings directly under them (an admin can add groups later).
    INSERT INTO #Seed ([ParentCode], [Code], [NodeType], [NameEs], [NameEn], [SortOrder], [Seats]) VALUES
        (NULL,         'ss',                'group',   N'Escuela Dominical',                    N'Sunday School',                       50, NULL),
        ('ss',         'ss_president',      'calling', N'Presidente de la Escuela Dominical',   N'Sunday School President',             10, 1),
        ('ss',         'ss_teacher',        'calling', N'Maestro de la Escuela Dominical',      N'Sunday School Teacher',               20, 4),
        (NULL,         'mission',           'group',   N'Obra misional',                        N'Missionary work',                     60, NULL),
        ('mission',    'mission_leader',    'calling', N'Líder misional del barrio',            N'Ward Mission Leader',                 10, 1),
        ('mission',    'ward_missionary',   'calling', N'Misionero de barrio',                  N'Ward Missionary',                     20, 6),
        (NULL,         'temple',            'group',   N'Templo e historia familiar',           N'Temple and family history',           70, NULL),
        ('temple',     'tfh_leader',        'calling', N'Líder de templo e historia familiar',  N'Temple and Family History Leader',    10, 1),
        ('temple',     'fh_consultant',     'calling', N'Consultor de historia familiar',       N'Family History Consultant',           20, 2),
        (NULL,         'activities',        'group',   N'Actividades del barrio',               N'Ward activities',                     80, NULL),
        ('activities', 'activities_leader', 'calling', N'Líder de actividades',                 N'Activities Leader',                   10, 1),
        (NULL,         'music',             'group',   N'Música',                               N'Music',                               90, NULL),
        ('music',      'music_director',    'calling', N'Director de música',                   N'Music Director',                      10, 1),
        ('music',      'pianist',           'calling', N'Pianista',                             N'Pianist',                             20, 1),
        ('music',      'organist',          'calling', N'Organista',                            N'Organist',                            30, 1),
        (NULL,         'other',             'group',   N'Otros llamamientos',                   N'Other callings',                     100, NULL),
        ('other',      'institute_rep',     'calling', N'Representante de instituto',          N'Institute Representative',            10, 1),
        ('other',      'communications',    'calling', N'Especialista en comunicaciones',       N'Communication Specialist',            20, 1);

    -- Parents are listed before their children, so inserting in order lets each row find its parent.
    DECLARE @seq int = 1, @max int = (SELECT MAX([Seq]) FROM #Seed);
    WHILE @seq <= @max
    BEGIN
        INSERT INTO [YSA].[CallingNodes] ([ParentId], [Code], [NodeType], [NameEs], [NameEn], [SortOrder], [Seats])
        SELECT p.[CallingNodeID], s.[Code], s.[NodeType], s.[NameEs], s.[NameEn], s.[SortOrder], s.[Seats]
        FROM #Seed s
        LEFT JOIN [YSA].[CallingNodes] p ON p.[Code] = s.[ParentCode]
        WHERE s.[Seq] = @seq
          AND (s.[ParentCode] IS NULL OR p.[CallingNodeID] IS NOT NULL)
          AND NOT EXISTS (SELECT 1 FROM [YSA].[CallingNodes] x WHERE x.[Code] = s.[Code]);
        SET @seq += 1;
    END;
    DROP TABLE #Seed;

    ---------------------------------------------------------------------------------------------------------------
    -- Match existing callings. Only texts that name exactly one catalog calling; everything else needs review.
    ---------------------------------------------------------------------------------------------------------------
    CREATE TABLE #Map ([OldText] nvarchar(150) NOT NULL, [Code] varchar(40) NOT NULL);
    INSERT INTO #Map VALUES
        (N'Obispo', 'bishop'), (N'Bishop', 'bishop'),
        (N'Primer consejero del obispado', 'bishopric_c1'), (N'Bishopric first counselor', 'bishopric_c1'),
        (N'Segundo consejero del obispado', 'bishopric_c2'), (N'Bishopric second counselor', 'bishopric_c2'),
        (N'Secretario de barrio', 'clerk'), (N'Ward clerk', 'clerk'),
        (N'Secretario ejecutivo', 'exec_secretary'), (N'Executive secretary', 'exec_secretary'),
        (N'Presidente de la Escuela Dominical', 'ss_president'), (N'Sunday School president', 'ss_president'),
        (N'Maestro de la Escuela Dominical', 'ss_teacher'), (N'Sunday School teacher', 'ss_teacher'),
        (N'Líder misional del barrio', 'mission_leader'), (N'Ward mission leader', 'mission_leader'),
        (N'Misionero de barrio', 'ward_missionary'), (N'Ward missionary', 'ward_missionary'),
        (N'Líder de templo e historia familiar', 'tfh_leader'), (N'Temple and family history leader', 'tfh_leader'),
        (N'Consultor de historia familiar', 'fh_consultant'), (N'Family history consultant', 'fh_consultant'),
        (N'Director de música', 'music_director'), (N'Music director', 'music_director'),
        (N'Pianista', 'pianist'), (N'Pianist', 'pianist'),
        (N'Organista', 'organist'), (N'Organist', 'organist'),
        (N'Líder de actividades', 'activities_leader'), (N'Activities leader', 'activities_leader'),
        (N'Representante de instituto', 'institute_rep'), (N'Institute representative', 'institute_rep'),
        (N'Especialista en comunicaciones', 'communications'), (N'Communication specialist', 'communications');

    -- The catalog's own calling names count too, but only names that belong to a single calling (not the EQ/RS copies).
    INSERT INTO #Map ([OldText], [Code])
    SELECT n.[Name], MIN(n.[Code])
    FROM (SELECT [NameEs] AS [Name], [Code] FROM [YSA].[CallingNodes] WHERE [NodeType] = 'calling'
          UNION ALL SELECT [NameEn], [Code] FROM [YSA].[CallingNodes] WHERE [NodeType] = 'calling') n
    WHERE NOT EXISTS (SELECT 1 FROM #Map m WHERE m.[OldText] = n.[Name])
    GROUP BY n.[Name]
    HAVING COUNT(DISTINCT n.[Code]) = 1;

    DECLARE @Matched int, @Review int;
    EXEC sys.sp_executesql N'UPDATE c
    SET c.[CallingNodeId] = n.[CallingNodeID]
    FROM [YSA].[Callings] c
    INNER JOIN #Map m ON m.[OldText] = LTRIM(RTRIM(c.[Position]))
    INNER JOIN [YSA].[CallingNodes] n ON n.[Code] = m.[Code] AND n.[NodeType] = ''calling''
    WHERE c.[CallingNodeId] IS NULL;
    SET @Matched = @@ROWCOUNT;
    SELECT @Review = COUNT(*) FROM [YSA].[Callings] WHERE [IsActive] = 1 AND [CallingNodeId] IS NULL;',
        N'@Matched int OUTPUT, @Review int OUTPUT', @Matched = @Matched OUTPUT, @Review = @Review OUTPUT;
    DROP TABLE #Map;
    PRINT CONCAT('Matched ', @Matched, ' existing calling(s); ', @Review, ' active calling row(s) need review.');

    ---------------------------------------------------------------------------------------------------------------
    -- Directory view: the calling's catalog node (the page builds the path from the catalog)
    ---------------------------------------------------------------------------------------------------------------
    EXEC sys.sp_executesql N'CREATE OR ALTER VIEW [YSA].[vwDirectory]
AS
-- The ward directory: who currently holds which calling, with their contact details and photo, and the calling''s
-- catalog node (YSA.CallingNodes code; the page groups the directory by its path). This is the only data a Member
-- can read. CallingNodeCode is NULL, and the organization columns are the old ones, for a calling that still
-- needs review.
SELECT
    c.[Proxy]           AS [CallingProxy],
    o.[Code]            AS [OrganizationCode],
    o.[NameEs]          AS [OrganizationNameEs],
    o.[NameEn]          AS [OrganizationNameEn],
    o.[SortOrder]       AS [OrganizationSortOrder],
    n.[Code]            AS [CallingNodeCode],
    c.[Position],
    c.[SinceDate],
    m.[Proxy]           AS [MemberProxy],
    m.[GivenNames],
    m.[Surnames],
    m.[PreferredName],
    c.[PersonName],
    m.[Phone],
    m.[PhoneE164],
    m.[Email],
    p.[Proxy]           AS [PhotoProxy]
FROM [YSA].[Callings] c
LEFT JOIN [YSA].[Organizations] o ON o.[OrganizationID] = c.[OrganizationId]
LEFT JOIN [YSA].[CallingNodes] n ON n.[CallingNodeID] = c.[CallingNodeId]
LEFT JOIN [YSA].[Members] m ON m.[MemberID] = c.[MemberId] AND m.[IsActive] = 1
LEFT JOIN [YSA].[Photos] p ON p.[PhotoID] = m.[PhotoId] AND p.[IsActive] = 1
WHERE c.[IsActive] = 1
  AND c.[Kind] = ''call''
  AND c.[IsDone] = 1
  AND c.[IsReleased] = 0;';
    PRINT 'Altered [YSA].[vwDirectory]';

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add the calling catalog tree (YSA.CallingNodes, Callings.CallingNodeId), EQ1/EQ2 and RS1/RS2', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
