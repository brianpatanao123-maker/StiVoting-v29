/* =====================================================================
   STEP 0 — Back up StiVotingDB before changing anything
   ---------------------------------------------------------------------
   Where to run:  SSMS → connect to your server (e.g. localhost\SQLEXPRESS)
                  → File > Open > File… → this file → Execute (F5).
   The database dropdown on the toolbar can be on any database.

   What it does:  writes a full backup file named
                  StiVotingDB-before-upgrade-YYYYMMDD-HHMM.bak
                  into SQL Server's default backup folder, and prints the path.
                  Nothing in the database is changed.
   ===================================================================== */
USE master;
GO
SET NOCOUNT ON;

IF DB_ID(N'StiVotingDB') IS NULL
BEGIN
    RAISERROR(N'StiVotingDB was not found on this server. Check the server name you connected to.', 16, 1);
    RETURN;
END;

DECLARE @dir  NVARCHAR(400) = CONVERT(NVARCHAR(400), SERVERPROPERTY('InstanceDefaultBackupPath'));
IF @dir IS NULL OR @dir = N''
    -- Older SQL Server versions: read the backup folder from the registry.
    EXEC master.dbo.xp_instance_regread N'HKEY_LOCAL_MACHINE', N'Software\Microsoft\MSSQLServer\MSSQLServer', N'BackupDirectory', @dir OUTPUT;

DECLARE @file NVARCHAR(500) = @dir + N'\StiVotingDB-before-upgrade-'
    + FORMAT(SYSDATETIME(), 'yyyyMMdd-HHmm') + N'.bak';

BACKUP DATABASE StiVotingDB TO DISK = @file WITH INIT, CHECKSUM, NAME = N'StiVotingDB before 2026-11 upgrade';
RESTORE VERIFYONLY FROM DISK = @file WITH CHECKSUM;

PRINT N'Backup saved and verified: ' + @file;
PRINT N'Keep this file until you are sure the upgrade works.';
GO
