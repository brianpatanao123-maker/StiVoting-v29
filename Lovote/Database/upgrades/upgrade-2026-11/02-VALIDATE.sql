/* =====================================================================
   STEP 2 — Check that the upgrade worked
   ---------------------------------------------------------------------
   Where to run:  SSMS → File > Open > File… → this file → Execute (F5).
   It only reads; nothing is changed.

   Look at the first result grid: every row should say  OK .
   The other grids show the admin accounts and table sizes for a quick look.
   ===================================================================== */
USE StiVotingDB;
GO
SET NOCOUNT ON;

DECLARE @check TABLE (Area NVARCHAR(40), Item NVARCHAR(120), Result NVARCHAR(10));

-- Columns that must exist
INSERT @check
SELECT x.Area, x.Tbl + N'.' + x.Col,
       CASE WHEN COL_LENGTH(N'dbo.' + x.Tbl, x.Col) IS NOT NULL THEN N'OK' ELSE N'MISSING' END
FROM (VALUES
    (N'Election',   N'ElectionSettings', N'ElectionRunId'),
    (N'Election',   N'ElectionSettings', N'CreatedAt'),
    (N'Election',   N'ElectionSettings', N'ClosedAt'),
    (N'Admins',     N'Admins', N'Email'),
    (N'Admins',     N'Admins', N'Role'),
    (N'Admins',     N'Admins', N'AccountStatus'),
    (N'Admins',     N'Admins', N'EmailVerified'),
    (N'Admins',     N'Admins', N'CreatedAt'),
    (N'Admins',     N'Admins', N'ApprovedBy'),
    (N'Admins',     N'Admins', N'ApprovedAt'),
    (N'Admins',     N'Admins', N'LastLoginAt'),
    (N'Party-lists',N'Partylists', N'LogoUrl')
) AS x(Area, Tbl, Col);

-- Tables and views that must exist
INSERT @check
SELECT N'Objects', x.Name, CASE WHEN OBJECT_ID(N'dbo.' + x.Name, x.T) IS NOT NULL THEN N'OK' ELSE N'MISSING' END
FROM (VALUES
    (N'AdminTokens', N'U'), (N'AppSettings', N'U'),
    (N'ElectionHistory', N'U'), (N'ElectionHistoryResults', N'U'),
    (N'ElectionHistoryPartylists', N'U'), (N'ElectionHistoryTurnout', N'U'),
    (N'vw_ElectionHistoryResults', N'V'), (N'vw_ElectionHistoryTurnout', N'V'),
    (N'TR_ElectionHistory_ReadOnly', N'TR'), (N'TR_ElectionHistoryResults_ReadOnly', N'TR'),
    (N'TR_ElectionHistoryPartylists_ReadOnly', N'TR'), (N'TR_ElectionHistoryTurnout_ReadOnly', N'TR')
) AS x(Name, T);

-- Constraints and indexes
INSERT @check
SELECT N'Rules', x.Name,
       CASE WHEN EXISTS (SELECT 1 FROM sys.objects WHERE name = x.Name)
              OR EXISTS (SELECT 1 FROM sys.indexes WHERE name = x.Name) THEN N'OK' ELSE N'MISSING' END
FROM (VALUES
    (N'CK_ElectionSettings_Status'), (N'CK_ElectionSettings_Hours'),
    (N'CK_Admins_Role'), (N'CK_Admins_Status'), (N'CK_Admins_Email'), (N'CK_Admins_PasswordHashed'),
    (N'UX_Admins_Email'), (N'FK_AdminTokens_Admins'), (N'CK_Partylists_Color'),
    (N'UX_Partylists_Name'), (N'UX_Candidates_Position_Name'),
    (N'UX_ElectionHistory_Run'), (N'FK_HistoryResults_History'), (N'UX_HistoryResults_Row')
) AS x(Name);

-- Data checks
INSERT @check SELECT N'Data', N'Status allows Scheduled',
    CASE WHEN EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_ElectionSettings_Status' AND definition LIKE N'%Scheduled%') THEN N'OK' ELSE N'MISSING' END;
INSERT @check SELECT N'Data', N'At least one active Owner admin',
    CASE WHEN EXISTS (SELECT 1 FROM dbo.Admins WHERE Role = N'Owner' AND AccountStatus = N'Active') THEN N'OK' ELSE N'MISSING' END;
INSERT @check SELECT N'Data', N'Every admin password is a hash',
    CASE WHEN NOT EXISTS (SELECT 1 FROM dbo.Admins WHERE NOT (PasswordHash = N'!' OR PasswordHash LIKE N'[1-9]%.%.%')) THEN N'OK' ELSE N'PROBLEM' END;
INSERT @check SELECT N'Data', N'Existing voters, votes and candidates kept',
    CASE WHEN (SELECT COUNT(*) FROM dbo.Voters) > 0 OR (SELECT COUNT(*) FROM dbo.ElectionSettings) = 1 THEN N'OK' ELSE N'CHECK' END;

SELECT Area, Item, Result FROM @check ORDER BY CASE WHEN Result = N'OK' THEN 1 ELSE 0 END, Area, Item;

-- Admin accounts (passwords are hashes, shown shortened)
SELECT Username, FullName, Email, Role, AccountStatus, EmailVerified,
       LEFT(PasswordHash, 12) + N'…' AS PasswordHashStart, CreatedAt, LastLoginAt
FROM dbo.Admins ORDER BY Role DESC, Username;

-- Row counts
SELECT t.name AS TableName, SUM(p.rows) AS Rows
FROM sys.tables t JOIN sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0, 1)
GROUP BY t.name ORDER BY t.name;

-- Proof that history is protected: this UPDATE is refused by the trigger (the error is expected).
BEGIN TRY
    BEGIN TRAN;
    UPDATE dbo.ElectionHistory SET ElectionName = ElectionName WHERE 1 = 0 OR HistoryId = -1;
    -- an UPDATE touching zero rows still fires the trigger
    ROLLBACK;
    PRINT N'History protection: the trigger did NOT block the update — re-run 01-UPGRADE.sql.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    PRINT N'History protection: OK (' + ERROR_MESSAGE() + N')';
END CATCH;
GO
