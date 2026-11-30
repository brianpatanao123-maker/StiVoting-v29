/* =====================================================================
   STI Voting — DEMO party-lists and candidates (for testing only)

   Gives every position that has no candidates yet two demo candidates
   (one from each demo party-list), so you can open voting and test.

   HOW TO USE
     1. STOP the voting server first (close its black window).
     2. Make sure the app has been started at least once
        (it fills the database with students, programs and positions).
     3. In SSMS: File > Open > this file > Execute (F5).
     4. Start the server again. Admin > Dashboard > "Open voting".

   Safe to run more than once: positions that already have candidates
   are skipped, and the two demo party-lists are only created once.
   To remove the demo data later, see the bottom of this file.
   ===================================================================== */

USE StiVotingDB;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;      -- any error cancels everything (nothing half-inserted)
BEGIN TRANSACTION;

DECLARE @next INT, @added INT = 0, @abante INT, @bayanihan INT;
SELECT @next = NextId FROM dbo.ElectionSettings WHERE SettingsId = 1;
IF @next IS NULL
    THROW 50000, N'The database is still empty. Start the STI Voting app once first, then run this script.', 1;

/* ---- 1. Two demo party-lists (created once) ---- */
SELECT @abante    = PartylistId FROM dbo.Partylists WHERE ShortName = N'ABANTE';
SELECT @bayanihan = PartylistId FROM dbo.Partylists WHERE ShortName = N'BAYANIHAN';

IF @abante IS NULL
BEGIN
    SET @abante = @next;  SET @next += 1;
    INSERT INTO dbo.Partylists (PartylistId, PartylistName, ShortName, Color, Motto)
    VALUES (@abante, N'Abante Partylist', N'ABANTE', '#0A5CA8', N'Forward together, for every Stian.');
END
IF @bayanihan IS NULL
BEGIN
    SET @bayanihan = @next;  SET @next += 1;
    INSERT INTO dbo.Partylists (PartylistId, PartylistName, ShortName, Color, Motto)
    VALUES (@bayanihan, N'Bayanihan Partylist', N'BAYANIHAN', '#0F8A5F', N'Service first, students always.');
END

/* ---- 2. Two candidates for every position without candidates ----
   Program: the position's own program (e.g. BSIT Representative → BSIT);
            College officers → BSIT, High School officers → STEM.
   Level:   the highest level of that program (4th Year / Grade 10 / Grade 12).
   Block:   College → A-401 style, JHS/SHS → section 1.                    */
;WITH NeedCandidates AS (
    SELECT p.PositionId, p.PositionName, p.SortOrder, p.YearLevel,
           COALESCE(p.CourseCode, CASE WHEN p.Department = N'Basic Education' THEN N'STEM' ELSE N'BSIT' END) AS CourseCode
    FROM dbo.Positions p
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Candidates c WHERE c.PositionId = p.PositionId)
),
Slots AS (
    SELECT n.*, s.Slot,
           ROW_NUMBER() OVER (ORDER BY n.SortOrder, n.PositionId, s.Slot) AS RowNo
    FROM NeedCandidates n
    CROSS JOIN (VALUES (1), (2)) AS s(Slot)
)
INSERT INTO dbo.Candidates (CandidateId, CandidateName, PositionId, PartylistId, CourseCode, YearLevel, Section, PhotoUrl, Platform)
SELECT  @next + s.RowNo - 1,
        CONCAT(s.PositionName, N' Candidate ', CASE s.Slot WHEN 1 THEN N'A' ELSE N'B' END),
        s.PositionId,
        CASE s.Slot WHEN 1 THEN @abante ELSE @bayanihan END,
        s.CourseCode,
        COALESCE(s.YearLevel, lvl.TopLevel),
        CASE WHEN c.Department = N'College'
             THEN CONCAT(N'A-', COALESCE(s.YearLevel, lvl.TopLevel), N'01')
             ELSE N'1' END,
        NULL,
        CASE s.Slot WHEN 1 THEN N'Demo platform: more study areas and free printing.'
                    ELSE N'Demo platform: monthly town halls and a transparent budget.' END
FROM Slots s
JOIN dbo.Courses c ON c.CourseCode = s.CourseCode
CROSS APPLY (SELECT MAX(CAST(value AS INT)) AS TopLevel
             FROM STRING_SPLIT(c.YearLevels, N',')) AS lvl;

SET @added = @@ROWCOUNT;

/* ---- 3. Move the app's id counter past the new rows ---- */
UPDATE dbo.ElectionSettings SET NextId = @next + @added WHERE SettingsId = 1;

COMMIT TRANSACTION;

PRINT CONCAT(N'Added ', @added, N' demo candidates. Start the server, then Admin > Dashboard > Open voting.');

/* Optional: open voting right away (uncomment the next line)
UPDATE dbo.ElectionSettings SET VotingStatus = N'Open' WHERE SettingsId = 1;
*/

/* Check the result */
SELECT p.SortOrder, p.PositionName, COALESCE(p.Department, N'Both') AS Department,
       c.CandidateName, pl.ShortName AS Partylist, c.CourseCode, c.YearLevel, c.Section
FROM dbo.Positions p
JOIN dbo.Candidates c       ON c.PositionId = p.PositionId
LEFT JOIN dbo.Partylists pl ON pl.PartylistId = c.PartylistId
ORDER BY p.SortOrder, c.CandidateId;
GO

/* =====================================================================
   REMOVE THE DEMO DATA (only BEFORE any votes are cast; stop the server first)
   Select the lines below (without the comment markers) and Execute:

   DELETE FROM dbo.Candidates WHERE CandidateName LIKE N'% Candidate A' OR CandidateName LIKE N'% Candidate B';
   DELETE FROM dbo.Partylists WHERE ShortName IN (N'ABANTE', N'BAYANIHAN')
       AND NOT EXISTS (SELECT 1 FROM dbo.Candidates c WHERE c.PartylistId = dbo.Partylists.PartylistId);
   ===================================================================== */
