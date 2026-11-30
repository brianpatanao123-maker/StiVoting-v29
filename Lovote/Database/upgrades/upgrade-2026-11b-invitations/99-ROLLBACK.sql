/* =====================================================================
   INVITATIONS UPDATE — ROLLBACK (only if you need to undo it)
   ---------------------------------------------------------------------
   Where to run:  SSMS → File > Open > File… → this file → Execute (F5).

   Use this only to go back to app version v27 or older.
   App v28 needs the update: without it, "Send invitation" shows an error.

   OPTION A (recommended if something went wrong right away):
     Restore the backup from step 0:
       SSMS → right-click Databases → Restore Database… → Device → pick
       StiVotingDB-before-invitations-….bak → Options: Overwrite → OK.
     That puts EVERYTHING back to the moment of the backup
     (votes or changes made after it are lost).

   OPTION B (below): put the old constraint back, keep all other data.
     Open invitation links are deleted first (they could not be stored under
     the old rule). Invited admins stay in the list as 'Invited'.
   ===================================================================== */
USE StiVotingDB;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;
    DELETE FROM dbo.AdminTokens WHERE Purpose = N'Invite';
    PRINT CONCAT(N'Invitation links removed: ', @@ROWCOUNT);

    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_AdminTokens_Purpose' AND parent_object_id = OBJECT_ID(N'dbo.AdminTokens'))
        ALTER TABLE dbo.AdminTokens DROP CONSTRAINT CK_AdminTokens_Purpose;
    ALTER TABLE dbo.AdminTokens WITH CHECK ADD CONSTRAINT CK_AdminTokens_Purpose
        CHECK (Purpose IN (N'VerifyEmail', N'ResetPassword'));
COMMIT TRANSACTION;

PRINT N'Rolled back: AdminTokens accepts only VerifyEmail and ResetPassword again.';
GO
