/* =====================================================================
   INVITATIONS UPDATE — STEP 0: back up StiVotingDB first
   ---------------------------------------------------------------------
   Where to run:  SSMS → connect to your server (e.g. localhost\SQLEXPRESS)
                  → File > Open > File… → this file → Execute (F5).
   What it does:  writes a full backup named
                  StiVotingDB-before-invitations-YYYYMMDD-HHMM.bak
                  into SQL Server's default backup folder, checks it, and prints the path.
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
    EXEC master.dbo.xp_instance_regread N'HKEY_LOCAL_MACHINE', N'Software\Microsoft\MSSQLServer\MSSQLServer', N'BackupDirectory', @dir OUTPUT;

DECLARE @file NVARCHAR(500) = @dir + N'\StiVotingDB-before-invitations-' + FORMAT(SYSDATETIME(), 'yyyyMMdd-HHmm') + N'.bak';

BACKUP DATABASE StiVotingDB TO DISK = @file WITH INIT, CHECKSUM, NAME = N'StiVotingDB before invitations update';
RESTORE VERIFYONLY FROM DISK = @file WITH CHECKSUM;

PRINT N'Backup saved and verified: ' + @file;
GO
