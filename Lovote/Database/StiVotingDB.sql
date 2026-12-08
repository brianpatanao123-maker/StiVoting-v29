/* =====================================================================
   STI Voting — SQL Server database
   Run this ONCE in SQL Server Management Studio (SSMS):
     1. Connect to your server (e.g.  localhost\SQLEXPRESS ).
     2. File > Open > File… > choose this file.
     3. Press Execute (F5).
   It creates the database StiVotingDB with all tables, keys and views.
   The app fills the tables on its first start (students from the class lists,
   programs, positions and the admin account). Re-running this script is safe:
   it only creates what doesn't exist yet.
   ===================================================================== */

IF DB_ID(N'StiVotingDB') IS NULL
    CREATE DATABASE StiVotingDB;
GO
ALTER DATABASE StiVotingDB SET AUTO_CLOSE OFF;   -- stays open, so the app never waits for it to reopen
GO

USE StiVotingDB;
GO

/* ---------- Election settings (exactly one row) ---------- */
IF OBJECT_ID(N'dbo.ElectionSettings', N'U') IS NULL
CREATE TABLE dbo.ElectionSettings (
    SettingsId     INT            NOT NULL CONSTRAINT PK_ElectionSettings PRIMARY KEY
                                  CONSTRAINT CK_ElectionSettings_OneRow CHECK (SettingsId = 1),
    ElectionName   NVARCHAR(200)  NOT NULL,
    SchoolYear     NVARCHAR(50)   NOT NULL,
    Campus         NVARCHAR(100)  NOT NULL,
    ElectionDate   DATE           NOT NULL,
    VotingOpens    TIME(0)        NOT NULL,
    VotingCloses   TIME(0)        NOT NULL,
    VotingStatus   NVARCHAR(10)   NOT NULL CONSTRAINT CK_ElectionSettings_Status CHECK (VotingStatus IN (N'Draft', N'Open', N'Closed')),
    SchemaVersion  INT            NOT NULL,
    NextId         INT            NOT NULL,   -- next id for positions, party-lists and candidates
    NextTicket     INT            NOT NULL    -- next voting ticket number (CV26-000001…)
);
GO

/* ---------- Programs / courses / strands ---------- */
IF OBJECT_ID(N'dbo.Courses', N'U') IS NULL
CREATE TABLE dbo.Courses (
    CourseCode   NVARCHAR(10)   NOT NULL CONSTRAINT PK_Courses PRIMARY KEY,
    CourseName   NVARCHAR(150)  NOT NULL,
    Department   NVARCHAR(30)   NOT NULL CONSTRAINT CK_Courses_Department CHECK (Department IN (N'College', N'Basic Education')),
    YearLevels   NVARCHAR(30)   NOT NULL,   -- allowed levels, e.g. '1,2,3,4' or '11,12'
    SortOrder    INT            NOT NULL
);
GO

/* ---------- Party-lists ---------- */
IF OBJECT_ID(N'dbo.Partylists', N'U') IS NULL
CREATE TABLE dbo.Partylists (
    PartylistId  INT            NOT NULL CONSTRAINT PK_Partylists PRIMARY KEY,
    PartylistName NVARCHAR(100) NOT NULL,
    ShortName    NVARCHAR(20)   NOT NULL,
    Color        CHAR(7)        NOT NULL,   -- e.g. #0A5CA8
    Motto        NVARCHAR(300)  NOT NULL CONSTRAINT DF_Partylists_Motto DEFAULT (N'')
);
GO

/* ---------- Ballot positions ---------- */
IF OBJECT_ID(N'dbo.Positions', N'U') IS NULL
CREATE TABLE dbo.Positions (
    PositionId    INT           NOT NULL CONSTRAINT PK_Positions PRIMARY KEY,
    PositionName  NVARCHAR(100) NOT NULL,
    PositionType  NVARCHAR(20)  NOT NULL CONSTRAINT CK_Positions_Type CHECK (PositionType IN (N'Officer', N'Representative')),
    SortOrder     INT           NOT NULL,
    Department    NVARCHAR(30)  NULL,       -- NULL = both departments
    CourseCode    NVARCHAR(10)  NULL CONSTRAINT FK_Positions_Courses REFERENCES dbo.Courses (CourseCode),   -- NULL = all programs
    YearLevel     INT           NULL,       -- NULL = all levels
    Seats         INT           NOT NULL CONSTRAINT DF_Positions_Seats DEFAULT 1   -- how many win, e.g. 2 Peace Officers
);
GO
IF COL_LENGTH(N'dbo.Positions', N'Seats') IS NULL
    ALTER TABLE dbo.Positions ADD Seats INT NOT NULL CONSTRAINT DF_Positions_Seats DEFAULT 1;
GO

/* ---------- Candidates ---------- */
IF OBJECT_ID(N'dbo.Candidates', N'U') IS NULL
CREATE TABLE dbo.Candidates (
    CandidateId   INT           NOT NULL CONSTRAINT PK_Candidates PRIMARY KEY,
    CandidateName NVARCHAR(150) NOT NULL,
    PositionId    INT           NOT NULL CONSTRAINT FK_Candidates_Positions REFERENCES dbo.Positions (PositionId),
    PartylistId   INT           NULL     CONSTRAINT FK_Candidates_Partylists REFERENCES dbo.Partylists (PartylistId),   -- NULL = Independent
    CourseCode    NVARCHAR(10)  NOT NULL CONSTRAINT FK_Candidates_Courses REFERENCES dbo.Courses (CourseCode),
    YearLevel     INT           NOT NULL,
    Section       NVARCHAR(10)  NOT NULL,   -- college block (A-101) or JHS/SHS section
    PhotoUrl      NVARCHAR(300) NULL,
    Platform      NVARCHAR(1000) NOT NULL CONSTRAINT DF_Candidates_Platform DEFAULT (N'')
);
GO

/* ---------- Voters (eligible students) ---------- */
IF OBJECT_ID(N'dbo.Voters', N'U') IS NULL
CREATE TABLE dbo.Voters (
    VoterId       CHAR(11)      NOT NULL CONSTRAINT PK_Voters PRIMARY KEY,   -- 11 digits, starts with 02000
    FullName      NVARCHAR(150) NOT NULL,
    CourseCode    NVARCHAR(10)  NOT NULL CONSTRAINT FK_Voters_Courses REFERENCES dbo.Courses (CourseCode),
    Department    NVARCHAR(30)  NOT NULL,
    YearLevel     INT           NOT NULL,
    Section       NVARCHAR(10)  NOT NULL,   -- college block (A-101) or JHS/SHS section
    CodeHash      NVARCHAR(200) NOT NULL,   -- voting code, hashed (PBKDF2) — used to sign in
    CodeEncrypted NVARCHAR(MAX) NULL,       -- voting code, encrypted — so the admin can show it
    HasVoted      BIT           NOT NULL CONSTRAINT DF_Voters_HasVoted DEFAULT (0),
    VotedAt       DATETIME2(0)  NULL,
    TicketNo      NVARCHAR(20)  NULL
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Voters_Course_Year')
    CREATE INDEX IX_Voters_Course_Year ON dbo.Voters (CourseCode, YearLevel, Section);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Voters_TicketNo')
    CREATE UNIQUE INDEX UX_Voters_TicketNo ON dbo.Voters (TicketNo) WHERE TicketNo IS NOT NULL;
GO
-- When this election's voting link was last e-mailed to the student (Dec 2026).
IF COL_LENGTH(N'dbo.Voters', N'LinkSentAt') IS NULL
    ALTER TABLE dbo.Voters ADD LinkSentAt DATETIME2(0) NULL;
GO

/* ---------- Student Voters: the whole campus (Dec 2026) ----------
   Every student who could vote, with their school e-mail and ONE voting code for every election.
   Each election's Voters table above lists the students its conditions pick from here, and records
   whether they voted in that election. LoVote fills this table from Voters on its first start. */
IF OBJECT_ID(N'dbo.Students', N'U') IS NULL
CREATE TABLE dbo.Students (
    VoterId       CHAR(11)      NOT NULL CONSTRAINT PK_Students PRIMARY KEY,   -- 02000 + the 6-digit LRN
    FullName      NVARCHAR(150) NOT NULL,
    CourseCode    NVARCHAR(10)  NOT NULL CONSTRAINT FK_Students_Courses REFERENCES dbo.Courses (CourseCode),
    Department    NVARCHAR(30)  NOT NULL,
    YearLevel     INT           NOT NULL,
    Section       NVARCHAR(10)  NOT NULL,
    Email         NVARCHAR(254) NULL,       -- school e-mail, e.g. codillo.410164@legazpi.sti.edu.ph
    CodeHash      NVARCHAR(200) NOT NULL,   -- voting code, hashed (PBKDF2) — used to sign in
    CodeEncrypted NVARCHAR(MAX) NULL        -- voting code, encrypted — for the admin and the e-mailed link
);
GO

/* ---------- Vote totals (secret ballot: no voter is stored with a vote) ---------- */
IF OBJECT_ID(N'dbo.VoteTallies', N'U') IS NULL
CREATE TABLE dbo.VoteTallies (
    TallyId      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_VoteTallies PRIMARY KEY,
    PositionId   INT NOT NULL CONSTRAINT FK_VoteTallies_Positions REFERENCES dbo.Positions (PositionId),
    CandidateId  INT NULL     CONSTRAINT FK_VoteTallies_Candidates REFERENCES dbo.Candidates (CandidateId),   -- NULL = Abstain
    VoteCount    INT NOT NULL CONSTRAINT CK_VoteTallies_Count CHECK (VoteCount >= 0)
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_VoteTallies_Position_Candidate')
    CREATE UNIQUE INDEX UX_VoteTallies_Position_Candidate ON dbo.VoteTallies (PositionId, CandidateId);
GO

/* ---------- Students removed after voting (so they can't vote again if re-added) ---------- */
IF OBJECT_ID(N'dbo.RemovedVoters', N'U') IS NULL
CREATE TABLE dbo.RemovedVoters (
    VoterId    CHAR(11)      NOT NULL CONSTRAINT PK_RemovedVoters PRIMARY KEY,
    FullName   NVARCHAR(150) NOT NULL,
    TicketNo   NVARCHAR(20)  NULL,
    VotedAt    DATETIME2(0)  NULL,
    RemovedAt  DATETIME2(0)  NOT NULL
);
GO

/* ---------- Admin accounts ---------- */
IF OBJECT_ID(N'dbo.Admins', N'U') IS NULL
CREATE TABLE dbo.Admins (
    Username     NVARCHAR(50)  NOT NULL CONSTRAINT PK_Admins PRIMARY KEY,
    FullName     NVARCHAR(100) NOT NULL,
    PasswordHash NVARCHAR(200) NOT NULL   -- PBKDF2 hash, never the plain password
);
GO

/* ---------- Encryption keys used by the app (voting codes, sign-in cookies) ---------- */
IF OBJECT_ID(N'dbo.DataProtectionKeys', N'U') IS NULL
CREATE TABLE dbo.DataProtectionKeys (
    FriendlyName NVARCHAR(200) NOT NULL CONSTRAINT PK_DataProtectionKeys PRIMARY KEY,
    KeyXml       NVARCHAR(MAX) NOT NULL
);
GO

/* =====================================================================
   Views — handy for checking results and turnout in SSMS
   ===================================================================== */
CREATE OR ALTER VIEW dbo.vw_Results AS
SELECT  p.SortOrder,
        p.PositionName,
        COALESCE(p.Department, N'Both') AS Department,
        c.CandidateName AS Candidate,
        COALESCE(pl.PartylistName, N'Independent') AS Partylist,
        COALESCE(t.VoteCount, 0) AS Votes
FROM    dbo.Positions p
JOIN      dbo.Candidates c   ON c.PositionId = p.PositionId
LEFT JOIN dbo.Partylists pl  ON pl.PartylistId = c.PartylistId
LEFT JOIN dbo.VoteTallies t  ON t.PositionId = p.PositionId AND t.CandidateId = c.CandidateId
UNION ALL
SELECT  p.SortOrder, p.PositionName, COALESCE(p.Department, N'Both'), N'(Abstain)', N'', t.VoteCount
FROM    dbo.VoteTallies t
JOIN    dbo.Positions p ON p.PositionId = t.PositionId
WHERE   t.CandidateId IS NULL;
GO

CREATE OR ALTER VIEW dbo.vw_Turnout AS
SELECT  v.Department,
        v.CourseCode,
        v.YearLevel,
        v.Section,
        COUNT(*)                                        AS Eligible,
        SUM(CASE WHEN v.HasVoted = 1 THEN 1 ELSE 0 END) AS Voted,
        CAST(100.0 * SUM(CASE WHEN v.HasVoted = 1 THEN 1 ELSE 0 END) / COUNT(*) AS DECIMAL(5,1)) AS TurnoutPercent
FROM    dbo.Voters v
GROUP BY v.Department, v.CourseCode, v.YearLevel, v.Section;
GO

/* Examples:
   SELECT * FROM dbo.vw_Results ORDER BY SortOrder, Votes DESC;
   SELECT * FROM dbo.vw_Turnout ORDER BY Department, CourseCode, YearLevel, Section;
   SELECT COUNT(*) AS Voters, SUM(CAST(HasVoted AS INT)) AS Voted FROM dbo.Voters;
*/
/* =====================================================================
   November 2026 additions (same as upgrades/upgrade-2026-11/01-UPGRADE.sql)
   ===================================================================== */
SET NOCOUNT ON;
GO
/* =====================================================================
   1. ElectionSettings  (the election that is being prepared or running)
   ===================================================================== */
IF COL_LENGTH(N'dbo.ElectionSettings', N'ElectionRunId') IS NULL
    ALTER TABLE dbo.ElectionSettings ADD ElectionRunId UNIQUEIDENTIFIER NOT NULL
        CONSTRAINT DF_ElectionSettings_RunId DEFAULT (NEWID());
GO
IF COL_LENGTH(N'dbo.ElectionSettings', N'CreatedAt') IS NULL
    ALTER TABLE dbo.ElectionSettings ADD CreatedAt DATETIME2(0) NOT NULL
        CONSTRAINT DF_ElectionSettings_CreatedAt DEFAULT (SYSUTCDATETIME());
GO
IF COL_LENGTH(N'dbo.ElectionSettings', N'ClosedAt') IS NULL
    ALTER TABLE dbo.ElectionSettings ADD ClosedAt DATETIME2(0) NULL;   -- when voting ended (UTC)
GO
-- Allow the new 'Scheduled' status: voting opens and closes by itself at the set date and times.
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_ElectionSettings_Status'
           AND definition NOT LIKE N'%Scheduled%')
    ALTER TABLE dbo.ElectionSettings DROP CONSTRAINT CK_ElectionSettings_Status;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_ElectionSettings_Status')
    ALTER TABLE dbo.ElectionSettings ADD CONSTRAINT CK_ElectionSettings_Status
        CHECK (VotingStatus IN (N'Draft', N'Scheduled', N'Open', N'Closed'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_ElectionSettings_Hours')
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.ElectionSettings WHERE VotingCloses <= VotingOpens)
        PRINT N'NOTE: voting hours end before they start; fix them in the app (Settings > Election). Hours check not added yet — re-run this script afterwards.';
    ELSE
        ALTER TABLE dbo.ElectionSettings ADD CONSTRAINT CK_ElectionSettings_Hours CHECK (VotingCloses > VotingOpens);
END
GO

/* =====================================================================
   2. Admins  (e-mail sign-in, approval, roles)
   ===================================================================== */
IF COL_LENGTH(N'dbo.Admins', N'Email') IS NULL
    ALTER TABLE dbo.Admins ADD Email NVARCHAR(254) NULL;
GO
IF COL_LENGTH(N'dbo.Admins', N'Role') IS NULL
    ALTER TABLE dbo.Admins ADD Role NVARCHAR(10) NOT NULL
        CONSTRAINT DF_Admins_Role DEFAULT (N'Admin');
GO
IF COL_LENGTH(N'dbo.Admins', N'AccountStatus') IS NULL
    ALTER TABLE dbo.Admins ADD AccountStatus NVARCHAR(10) NOT NULL
        CONSTRAINT DF_Admins_Status DEFAULT (N'Active');      -- existing accounts stay usable
GO
IF COL_LENGTH(N'dbo.Admins', N'EmailVerified') IS NULL
    ALTER TABLE dbo.Admins ADD EmailVerified BIT NOT NULL
        CONSTRAINT DF_Admins_EmailVerified DEFAULT (0);
GO
IF COL_LENGTH(N'dbo.Admins', N'CreatedAt') IS NULL
    ALTER TABLE dbo.Admins ADD CreatedAt DATETIME2(0) NOT NULL
        CONSTRAINT DF_Admins_CreatedAt DEFAULT (SYSUTCDATETIME());
GO
IF COL_LENGTH(N'dbo.Admins', N'ApprovedBy') IS NULL
    ALTER TABLE dbo.Admins ADD ApprovedBy NVARCHAR(50) NULL;  -- username of the owner who approved
GO
IF COL_LENGTH(N'dbo.Admins', N'ApprovedAt') IS NULL
    ALTER TABLE dbo.Admins ADD ApprovedAt DATETIME2(0) NULL;
GO
IF COL_LENGTH(N'dbo.Admins', N'LastLoginAt') IS NULL
    ALTER TABLE dbo.Admins ADD LastLoginAt DATETIME2(0) NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Admins_Role')
    ALTER TABLE dbo.Admins ADD CONSTRAINT CK_Admins_Role CHECK (Role IN (N'Owner', N'Admin'));
GO
-- Invited = owner allowed this e-mail, account not created yet · Pending = signed up, waiting for approval
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Admins_Status')
    ALTER TABLE dbo.Admins ADD CONSTRAINT CK_Admins_Status
        CHECK (AccountStatus IN (N'Invited', N'Pending', N'Active', N'Disabled'));
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Admins_Email')
    ALTER TABLE dbo.Admins ADD CONSTRAINT CK_Admins_Email
        CHECK (Email IS NULL OR (Email LIKE N'%_@_%._%' AND Email NOT LIKE N'% %'));
GO
-- Only hashed passwords may be stored. The app stores PBKDF2 hashes as  iterations.salt.hash ;
-- '!' marks an invited account that has no password yet. A plain password is rejected.
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Admins_PasswordHashed')
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.Admins WHERE NOT (PasswordHash = N'!' OR PasswordHash LIKE N'[1-9]%.%.%'))
        PRINT N'WARNING: some admin rows do not hold a hashed password. Reset those passwords in the app, then re-run this script.';
    ELSE
        ALTER TABLE dbo.Admins ADD CONSTRAINT CK_Admins_PasswordHashed
            CHECK (PasswordHash = N'!' OR (PasswordHash LIKE N'[1-9]%.%.%' AND LEN(PasswordHash) >= 40));
END
GO
-- One account per e-mail address (the database collation ignores upper/lower case).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Admins_Email')
    CREATE UNIQUE INDEX UX_Admins_Email ON dbo.Admins (Email) WHERE Email IS NOT NULL;
GO
-- The existing administrator becomes the Owner (the only role that can approve other admins).
IF NOT EXISTS (SELECT 1 FROM dbo.Admins WHERE Role = N'Owner' AND AccountStatus = N'Active')
    UPDATE dbo.Admins SET Role = N'Owner', AccountStatus = N'Active'
    WHERE Username = (SELECT TOP (1) Username FROM dbo.Admins
                      ORDER BY CASE WHEN Username = N'admin' THEN 0 ELSE 1 END, Username);
GO

/* =====================================================================
   3. AdminTokens  (e-mail verification and password-reset codes)
      Only a hash of each code is stored. Codes expire, are single-use,
      and allow at most 5 wrong tries.
   ===================================================================== */
IF OBJECT_ID(N'dbo.AdminTokens', N'U') IS NULL
CREATE TABLE dbo.AdminTokens (
    TokenId     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AdminTokens PRIMARY KEY,
    Username    NVARCHAR(50)  NOT NULL CONSTRAINT FK_AdminTokens_Admins REFERENCES dbo.Admins (Username) ON DELETE CASCADE,
    Purpose     NVARCHAR(16)  NOT NULL CONSTRAINT CK_AdminTokens_Purpose CHECK (Purpose IN (N'VerifyEmail', N'ResetPassword', N'Invite')),
    CodeHash    NVARCHAR(200) NOT NULL,      -- PBKDF2 hash of the code, never the code itself
    CreatedAt   DATETIME2(0)  NOT NULL,
    ExpiresAt   DATETIME2(0)  NOT NULL,
    UsedAt      DATETIME2(0)  NULL,          -- set when the code is used or replaced
    Attempts    INT           NOT NULL CONSTRAINT DF_AdminTokens_Attempts DEFAULT (0),
    RequestIp   NVARCHAR(45)  NULL,
    CONSTRAINT CK_AdminTokens_Expiry   CHECK (ExpiresAt > CreatedAt),
    CONSTRAINT CK_AdminTokens_Attempts CHECK (Attempts BETWEEN 0 AND 10)
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AdminTokens_Lookup')
    CREATE INDEX IX_AdminTokens_Lookup ON dbo.AdminTokens (Username, Purpose, UsedAt) INCLUDE (ExpiresAt, Attempts);
GO

/* =====================================================================
   4. Partylists  (logo image on the party-list buttons)
   ===================================================================== */
IF COL_LENGTH(N'dbo.Partylists', N'LogoUrl') IS NULL
    ALTER TABLE dbo.Partylists ADD LogoUrl NVARCHAR(300) NULL;   -- e.g. /uploads/party-1001-....png
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Partylists_Color')
    ALTER TABLE dbo.Partylists ADD CONSTRAINT CK_Partylists_Color
        CHECK (Color LIKE N'#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]');
GO
-- No two party-lists with the same name, no two candidates with the same name for one position.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Partylists_Name')
BEGIN
    IF EXISTS (SELECT PartylistName FROM dbo.Partylists GROUP BY PartylistName HAVING COUNT(*) > 1)
        PRINT N'NOTE: two party-lists share a name; rename one in the app, then re-run to add the duplicate check.';
    ELSE CREATE UNIQUE INDEX UX_Partylists_Name ON dbo.Partylists (PartylistName);
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Candidates_Position_Name')
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.Candidates GROUP BY PositionId, CandidateName HAVING COUNT(*) > 1)
        PRINT N'NOTE: a position lists the same candidate twice; fix it in the app, then re-run to add the duplicate check.';
    ELSE CREATE UNIQUE INDEX UX_Candidates_Position_Name ON dbo.Candidates (PositionId, CandidateName);
END
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Candidates_Position')
    CREATE INDEX IX_Candidates_Position ON dbo.Candidates (PositionId) INCLUDE (PartylistId);
GO

/* =====================================================================
   5. AppSettings  (one row per setting, value is text or JSON)
      Keys used by the app: theme.colors, presentation.options,
      presentation.tokenHash, site.banner
   ===================================================================== */
IF OBJECT_ID(N'dbo.AppSettings', N'U') IS NULL
CREATE TABLE dbo.AppSettings (
    SettingKey   NVARCHAR(100) NOT NULL CONSTRAINT PK_AppSettings PRIMARY KEY,
    SettingValue NVARCHAR(MAX) NOT NULL,
    CONSTRAINT CK_AppSettings_Key CHECK (SettingKey NOT LIKE N'% %' AND LEN(SettingKey) > 0)
);
GO

/* =====================================================================
   6. Election history  (kept forever; resetting an election never touches it)
      The secret ballot is kept: history stores totals, never who voted for whom.
   ===================================================================== */
IF OBJECT_ID(N'dbo.ElectionHistory', N'U') IS NULL
CREATE TABLE dbo.ElectionHistory (
    HistoryId       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ElectionHistory PRIMARY KEY,
    ElectionRunId   UNIQUEIDENTIFIER  NOT NULL,   -- = ElectionSettings.ElectionRunId of that election
    ElectionName    NVARCHAR(200)     NOT NULL,
    SchoolYear      NVARCHAR(50)      NOT NULL,
    Campus          NVARCHAR(100)     NOT NULL,
    ElectionDate    DATE              NOT NULL,
    VotingOpens     TIME(0)           NOT NULL,
    VotingCloses    TIME(0)           NOT NULL,
    ClosedAt        DATETIME2(0)      NULL,
    ArchivedAt      DATETIME2(0)      NOT NULL,
    ArchivedBy      NVARCHAR(50)      NULL,       -- admin username, or 'system' for automatic closing
    EligibleVoters  INT               NOT NULL CONSTRAINT CK_ElectionHistory_Eligible CHECK (EligibleVoters >= 0),
    BallotsCast     INT               NOT NULL CONSTRAINT CK_ElectionHistory_Ballots  CHECK (BallotsCast >= 0),
    CONSTRAINT UX_ElectionHistory_Run UNIQUE (ElectionRunId)        -- an election is archived only once
);
GO
IF OBJECT_ID(N'dbo.ElectionHistoryResults', N'U') IS NULL
CREATE TABLE dbo.ElectionHistoryResults (
    HistoryResultId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ElectionHistoryResults PRIMARY KEY,
    HistoryId       INT            NOT NULL CONSTRAINT FK_HistoryResults_History REFERENCES dbo.ElectionHistory (HistoryId),
    PositionSort    INT            NOT NULL,
    PositionName    NVARCHAR(100)  NOT NULL,
    PositionType    NVARCHAR(20)   NOT NULL,
    Department      NVARCHAR(30)   NULL,          -- NULL = both departments
    Scope           NVARCHAR(150)  NOT NULL,      -- who could vote for it, e.g. 'BSIT · All levels'
    EligibleVoters  INT            NOT NULL,
    CandidateName   NVARCHAR(150)  NULL,          -- NULL = Abstain
    PartylistName   NVARCHAR(100)  NULL,          -- NULL = Independent (or Abstain)
    PartylistColor  CHAR(7)        NULL,
    CourseCode      NVARCHAR(10)   NULL,
    YearLevel       INT            NULL,
    Votes           INT            NOT NULL CONSTRAINT CK_HistoryResults_Votes CHECK (Votes >= 0),
    RankNo          INT            NULL,          -- 1 = most votes (ties share a rank); NULL for Abstain
    IsWinner        BIT            NOT NULL CONSTRAINT DF_HistoryResults_Winner DEFAULT (0)
);
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_HistoryResults_Row')
    CREATE UNIQUE INDEX UX_HistoryResults_Row ON dbo.ElectionHistoryResults (HistoryId, PositionName, CandidateName);
GO
IF OBJECT_ID(N'dbo.ElectionHistoryPartylists', N'U') IS NULL
CREATE TABLE dbo.ElectionHistoryPartylists (
    HistoryId       INT            NOT NULL CONSTRAINT FK_HistoryPartylists_History REFERENCES dbo.ElectionHistory (HistoryId),
    PartylistName   NVARCHAR(100)  NOT NULL,
    ShortName       NVARCHAR(20)   NOT NULL,
    Color           CHAR(7)        NOT NULL,
    Motto           NVARCHAR(300)  NOT NULL,
    CandidateCount  INT            NOT NULL,
    PositionsWon    INT            NOT NULL,
    TotalVotes      INT            NOT NULL,
    CONSTRAINT PK_ElectionHistoryPartylists PRIMARY KEY (HistoryId, PartylistName)
);
GO
IF OBJECT_ID(N'dbo.ElectionHistoryTurnout', N'U') IS NULL
CREATE TABLE dbo.ElectionHistoryTurnout (
    HistoryId   INT           NOT NULL CONSTRAINT FK_HistoryTurnout_History REFERENCES dbo.ElectionHistory (HistoryId),
    Department  NVARCHAR(30)  NOT NULL,
    CourseCode  NVARCHAR(10)  NOT NULL,
    YearLevel   INT           NOT NULL,
    Section     NVARCHAR(10)  NOT NULL,
    Eligible    INT           NOT NULL CONSTRAINT CK_HistoryTurnout_Eligible CHECK (Eligible >= 0),
    Voted       INT           NOT NULL CONSTRAINT CK_HistoryTurnout_Voted CHECK (Voted >= 0),
    CONSTRAINT PK_ElectionHistoryTurnout PRIMARY KEY (HistoryId, CourseCode, YearLevel, Section),
    CONSTRAINT CK_HistoryTurnout_Range CHECK (Voted <= Eligible)
);
GO

/* History is write-once: rows can be added, never changed or deleted.
   (To remove a test archive on purpose, see 99-ROLLBACK.sql, section B.) */
CREATE OR ALTER TRIGGER dbo.TR_ElectionHistory_ReadOnly ON dbo.ElectionHistory
AFTER UPDATE, DELETE AS
BEGIN
    IF ISNULL(CONVERT(INT, SESSION_CONTEXT(N'sti_allow_history_change')), 0) = 1 RETURN;
    RAISERROR(N'Election history is read-only.', 16, 1); ROLLBACK TRANSACTION;
END;
GO
CREATE OR ALTER TRIGGER dbo.TR_ElectionHistoryResults_ReadOnly ON dbo.ElectionHistoryResults
AFTER UPDATE, DELETE AS
BEGIN
    IF ISNULL(CONVERT(INT, SESSION_CONTEXT(N'sti_allow_history_change')), 0) = 1 RETURN;
    RAISERROR(N'Election history is read-only.', 16, 1); ROLLBACK TRANSACTION;
END;
GO
CREATE OR ALTER TRIGGER dbo.TR_ElectionHistoryPartylists_ReadOnly ON dbo.ElectionHistoryPartylists
AFTER UPDATE, DELETE AS
BEGIN
    IF ISNULL(CONVERT(INT, SESSION_CONTEXT(N'sti_allow_history_change')), 0) = 1 RETURN;
    RAISERROR(N'Election history is read-only.', 16, 1); ROLLBACK TRANSACTION;
END;
GO
CREATE OR ALTER TRIGGER dbo.TR_ElectionHistoryTurnout_ReadOnly ON dbo.ElectionHistoryTurnout
AFTER UPDATE, DELETE AS
BEGIN
    IF ISNULL(CONVERT(INT, SESSION_CONTEXT(N'sti_allow_history_change')), 0) = 1 RETURN;
    RAISERROR(N'Election history is read-only.', 16, 1); ROLLBACK TRANSACTION;
END;
GO

/* =====================================================================
   7. Views for checking history in SSMS (and exporting it)
   ===================================================================== */
CREATE OR ALTER VIEW dbo.vw_ElectionHistoryResults AS
SELECT  h.HistoryId, h.ElectionName, h.SchoolYear, h.ElectionDate,
        r.PositionSort, r.PositionName, COALESCE(r.Department, N'All') AS Department, r.Scope,
        r.RankNo, COALESCE(r.CandidateName, N'(Abstain)') AS Candidate,
        COALESCE(r.PartylistName, CASE WHEN r.CandidateName IS NULL THEN N'' ELSE N'Independent' END) AS Partylist,
        r.Votes,
        CAST(100.0 * r.Votes / NULLIF(SUM(r.Votes) OVER (PARTITION BY r.HistoryId, r.PositionName), 0) AS DECIMAL(5,1)) AS SharePercent,
        r.IsWinner
FROM    dbo.ElectionHistory h
JOIN    dbo.ElectionHistoryResults r ON r.HistoryId = h.HistoryId;
GO
CREATE OR ALTER VIEW dbo.vw_ElectionHistoryTurnout AS
SELECT  h.HistoryId, h.ElectionName, h.SchoolYear, t.Department, t.CourseCode, t.YearLevel,
        SUM(t.Eligible) AS Eligible, SUM(t.Voted) AS Voted,
        CAST(100.0 * SUM(t.Voted) / NULLIF(SUM(t.Eligible), 0) AS DECIMAL(5,1)) AS TurnoutPercent
FROM    dbo.ElectionHistory h
JOIN    dbo.ElectionHistoryTurnout t ON t.HistoryId = h.HistoryId
GROUP BY h.HistoryId, h.ElectionName, h.SchoolYear, t.Department, t.CourseCode, t.YearLevel;
GO



/* ---------- Organizations: other elections. The app makes each one's own tables (schema org1, org2...) when it is added. ---------- */
IF OBJECT_ID(N'dbo.Organizations', N'U') IS NULL
CREATE TABLE dbo.Organizations (
    OrganizationId   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Organizations PRIMARY KEY,
    OrganizationName NVARCHAR(60)  NOT NULL CONSTRAINT UX_Organizations_Name UNIQUE,
    Details          NVARCHAR(500) NOT NULL,
    CreatedAt        DATETIME2(0)  NOT NULL,
    CreatedBy        NVARCHAR(50)  NOT NULL
);
GO

PRINT N'StiVotingDB is ready. Start the STI Voting app — it fills the tables on first start.';
GO
