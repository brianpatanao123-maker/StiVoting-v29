/* =====================================================================
   INVITATIONS UPDATE — STEP 2: check the update (read-only)
   ---------------------------------------------------------------------
   Where to run:  SSMS → File > Open > File… → this file → Execute (F5).
   Nothing is changed. In the first grid every row should say  OK .
   ===================================================================== */
USE StiVotingDB;
GO
SET NOCOUNT ON;

SELECT N'CK_AdminTokens_Purpose allows Invite' AS [Check],
       CASE WHEN EXISTS (SELECT 1 FROM sys.check_constraints
                         WHERE name = N'CK_AdminTokens_Purpose' AND parent_object_id = OBJECT_ID(N'dbo.AdminTokens')
                           AND definition LIKE N'%Invite%' AND is_not_trusted = 0 AND is_disabled = 0)
            THEN N'OK' ELSE N'NOT DONE' END AS Result
UNION ALL
SELECT N'Still refuses unknown purposes',
       CASE WHEN EXISTS (SELECT 1 FROM sys.check_constraints
                         WHERE name = N'CK_AdminTokens_Purpose' AND definition LIKE N'%VerifyEmail%' AND definition LIKE N'%ResetPassword%')
            THEN N'OK' ELSE N'CHECK' END
UNION ALL
SELECT N'Every admin has a status',
       CASE WHEN NOT EXISTS (SELECT 1 FROM dbo.Admins WHERE AccountStatus NOT IN (N'Invited', N'Pending', N'Active', N'Disabled')) THEN N'OK' ELSE N'CHECK' END
UNION ALL
SELECT N'At least one active Owner',
       CASE WHEN EXISTS (SELECT 1 FROM dbo.Admins WHERE Role = N'Owner' AND AccountStatus = N'Active') THEN N'OK' ELSE N'MISSING' END;

-- The constraint as stored
SELECT name, definition FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.AdminTokens');

-- Open invitations (after you send some from Settings → Admins). Secrets are only stored as hashes.
SELECT a.Username, a.Email, a.Role, t.CreatedAt, t.ExpiresAt, t.Attempts
FROM dbo.AdminTokens t JOIN dbo.Admins a ON a.Username = t.Username
WHERE t.Purpose = N'Invite' AND t.UsedAt IS NULL AND t.ExpiresAt > SYSUTCDATETIME()
ORDER BY t.CreatedAt DESC;

-- Optional test inside a transaction that is always rolled back (nothing is kept):
-- BEGIN TRAN;
--   DECLARE @u NVARCHAR(50) = (SELECT TOP 1 Username FROM dbo.Admins);
--   INSERT dbo.AdminTokens (Username, Purpose, CodeHash, CreatedAt, ExpiresAt) VALUES (@u, N'Invite', N'x', SYSUTCDATETIME(), DATEADD(DAY, 7, SYSUTCDATETIME()));
--   PRINT N'Insert with Purpose = Invite works.';
-- ROLLBACK;
GO
