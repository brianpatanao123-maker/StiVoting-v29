STI VOTING — DATABASE UPDATE FOR ADMIN INVITATIONS (app v28)
============================================================

Nothing here has been run on your server. You run these yourself in SSMS.

WHY
---
Admin accounts are now created by invitation only. An Owner enters an e-mail in
Settings > Admins; that e-mail gets a one-time link (valid 7 days) and only that
link, for that e-mail, can create the account.

The link's secret is stored the same way as the 6-digit codes: only a hash, in the
existing table dbo.AdminTokens. The only database change is to let that table
accept one more kind of token: Purpose = 'Invite'.

WHAT I CHECKED / ASSUMED
------------------------
- Your database already has the 2026-11 upgrade (dbo.AdminTokens exists, dbo.Admins
  has AccountStatus with 'Invited'). If not, run folder upgrade-2026-11 first;
  its 01-UPGRADE.sql already includes 'Invite' now.
- dbo.Admins already supports AccountStatus = 'Invited' — no change needed there.
- No new tables, columns, keys or relationships. No data is changed or deleted.

ORDER (SSMS: File > Open > File..., then Execute / F5)
------------------------------------------------------
  1. Stop the voting app (close its window), so nothing writes during the update.
  2. 00-BACKUP-FIRST.sql   backup + verify (prints where the .bak file is)
  3. 01-UPGRADE.sql        changes CK_AdminTokens_Purpose  (takes under a second)
  4. 02-VALIDATE.sql       read-only check: every row should say OK
  5. Start the app v28 again.

UNDO
----
  99-ROLLBACK.sql  (option A: restore the backup; option B: script puts the old rule back)

FRESH INSTALL
-------------
  Database\StiVotingDB.sql already includes this change. You don't need this folder.
