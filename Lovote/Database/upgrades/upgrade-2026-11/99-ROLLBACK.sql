/* =====================================================================
   ROLLBACK — only if you need to undo the upgrade
   ---------------------------------------------------------------------
   Three separate options. Run ONLY the section you need: select its lines
   in SSMS with the mouse, then press F5 (Execute runs just the selection).
   Stop the voting app first.
   ===================================================================== */


/* ---------------------------------------------------------------------
   A. RESTORE THE BACKUP from 00-BACKUP-FIRST.sql   (simplest, undoes everything)
      Everything done after the backup is lost (votes, voters, settings).
      Replace the file path with the one 00-BACKUP-FIRST.sql printed.
   --------------------------------------------------------------------- */
/*
USE master;
ALTER DATABASE StiVotingDB SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
RESTORE DATABASE StiVotingDB
    FROM DISK = N'C:\Program Files\Microsoft SQL Server\MSSQL16.SQLEXPRESS\MSSQL\Backup\StiVotingDB-before-upgrade-20261115-0900.bak'
    WITH REPLACE, CHECKSUM;
ALTER DATABASE StiVotingDB SET MULTI_USER;
*/


/* ---------------------------------------------------------------------
   B. DELETE ONE ARCHIVED ELECTION from history (for example a test run)
      History is normally read-only; this unlocks it for this window only.
      Find the HistoryId first:  SELECT * FROM dbo.ElectionHistory;
   --------------------------------------------------------------------- */
/*
USE StiVotingDB;
DECLARE @HistoryId INT = 0;          -- <== put the HistoryId here
EXEC sys.sp_set_session_context @key = N'sti_allow_history_change', @value = 1;
BEGIN TRAN;
    DELETE FROM dbo.ElectionHistoryResults    WHERE HistoryId = @HistoryId;
    DELETE FROM dbo.ElectionHistoryPartylists WHERE HistoryId = @HistoryId;
    DELETE FROM dbo.ElectionHistoryTurnout    WHERE HistoryId = @HistoryId;
    DELETE FROM dbo.ElectionHistory           WHERE HistoryId = @HistoryId;
COMMIT;
EXEC sys.sp_set_session_context @key = N'sti_allow_history_change', @value = 0;
*/


/* ---------------------------------------------------------------------
   C. REMOVE THE NEW TABLES AND COLUMNS (go back to the previous app version)
      Deletes election history, admin e-mail data, settings and party-list logos.
      Admin accounts that were added after the upgrade are deleted too, because
      the old app can't sign them in (the original 'admin' account stays).
   --------------------------------------------------------------------- */
/*
USE StiVotingDB;
SET XACT_ABORT ON;
BEGIN TRAN;

DROP VIEW    IF EXISTS dbo.vw_ElectionHistoryResults, dbo.vw_ElectionHistoryTurnout;
DROP TRIGGER IF EXISTS dbo.TR_ElectionHistory_ReadOnly, dbo.TR_ElectionHistoryResults_ReadOnly,
                       dbo.TR_ElectionHistoryPartylists_ReadOnly, dbo.TR_ElectionHistoryTurnout_ReadOnly;
DROP TABLE   IF EXISTS dbo.ElectionHistoryResults, dbo.ElectionHistoryPartylists, dbo.ElectionHistoryTurnout;
DROP TABLE   IF EXISTS dbo.ElectionHistory;
DROP TABLE   IF EXISTS dbo.AdminTokens, dbo.AppSettings;

DELETE FROM dbo.Admins WHERE Role <> N'Owner' AND Username <> N'admin';

DROP INDEX IF EXISTS UX_Admins_Email ON dbo.Admins;
ALTER TABLE dbo.Admins DROP CONSTRAINT IF EXISTS CK_Admins_Role, CK_Admins_Status, CK_Admins_Email, CK_Admins_PasswordHashed,
                                               DF_Admins_Role, DF_Admins_Status, DF_Admins_EmailVerified, DF_Admins_CreatedAt;
ALTER TABLE dbo.Admins DROP COLUMN IF EXISTS Email, Role, AccountStatus, EmailVerified, CreatedAt, ApprovedBy, ApprovedAt, LastLoginAt;

DROP INDEX IF EXISTS UX_Partylists_Name ON dbo.Partylists;
DROP INDEX IF EXISTS UX_Candidates_Position_Name ON dbo.Candidates;
DROP INDEX IF EXISTS IX_Candidates_Position ON dbo.Candidates;
ALTER TABLE dbo.Partylists DROP CONSTRAINT IF EXISTS CK_Partylists_Color;
ALTER TABLE dbo.Partylists DROP COLUMN IF EXISTS LogoUrl;

UPDATE dbo.ElectionSettings SET VotingStatus = N'Draft' WHERE VotingStatus = N'Scheduled';
ALTER TABLE dbo.ElectionSettings DROP CONSTRAINT IF EXISTS CK_ElectionSettings_Status, CK_ElectionSettings_Hours,
                                                         DF_ElectionSettings_RunId, DF_ElectionSettings_CreatedAt;
ALTER TABLE dbo.ElectionSettings ADD CONSTRAINT CK_ElectionSettings_Status CHECK (VotingStatus IN (N'Draft', N'Open', N'Closed'));
ALTER TABLE dbo.ElectionSettings DROP COLUMN IF EXISTS ElectionRunId, CreatedAt, ClosedAt;

COMMIT;
PRINT N'Upgrade removed. Use the previous version of the app (v19).';
*/
