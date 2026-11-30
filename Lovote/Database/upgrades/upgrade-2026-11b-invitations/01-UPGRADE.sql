/* =====================================================================
   INVITATIONS UPDATE — STEP 1: allow invitation links in AdminTokens
   ---------------------------------------------------------------------
   Needed by app version v28 (admin accounts by invitation only).

   Where to run:  SSMS → File > Open > File… → this file → Execute (F5).
                  Run 00-BACKUP-FIRST.sql before this.
   Depends on:    the 2026-11 upgrade (folder upgrade-2026-11) — table dbo.AdminTokens
                  must already exist. The script stops with a message if it doesn't.

   What changes (one thing only):
     dbo.AdminTokens  check constraint CK_AdminTokens_Purpose
         before:  Purpose IN ('VerifyEmail', 'ResetPassword')
         after:   Purpose IN ('VerifyEmail', 'ResetPassword', 'Invite')

   Nothing else changes: no table, column, row, key or relationship is added,
   removed or edited. Existing codes keep working.

   How invitation links are stored (same columns as the 6-digit codes):
     Username   the invited admin row (dbo.Admins, AccountStatus = 'Invited')
     Purpose    'Invite'
     CodeHash   PBKDF2 hash of the link's random 256-bit secret (the secret itself is never stored)
     ExpiresAt  7 days after it is sent;  UsedAt  set when used, cancelled or replaced

   Safe to run more than once: if the constraint already allows 'Invite', nothing happens.
   ===================================================================== */
USE StiVotingDB;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID(N'dbo.AdminTokens', N'U') IS NULL
BEGIN
    RAISERROR(N'dbo.AdminTokens was not found. Run the 2026-11 upgrade (folder upgrade-2026-11) first. Nothing was changed.', 16, 1);
    RETURN;
END;

IF EXISTS (SELECT 1 FROM sys.check_constraints
           WHERE name = N'CK_AdminTokens_Purpose' AND parent_object_id = OBJECT_ID(N'dbo.AdminTokens')
             AND definition LIKE N'%Invite%')
BEGIN
    PRINT N'Already done: AdminTokens accepts invitation links. Nothing was changed.';
    RETURN;
END;

BEGIN TRANSACTION;
    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_AdminTokens_Purpose' AND parent_object_id = OBJECT_ID(N'dbo.AdminTokens'))
        ALTER TABLE dbo.AdminTokens DROP CONSTRAINT CK_AdminTokens_Purpose;

    ALTER TABLE dbo.AdminTokens WITH CHECK ADD CONSTRAINT CK_AdminTokens_Purpose
        CHECK (Purpose IN (N'VerifyEmail', N'ResetPassword', N'Invite'));
COMMIT TRANSACTION;

PRINT N'Done: AdminTokens now accepts invitation links (Purpose = ''Invite'').';
PRINT N'Next: run 02-VALIDATE.sql.';
GO
