STI VOTING — DATABASE UPGRADE (November 2026)
==============================================

These scripts change your existing StiVotingDB so it works with app version v20.
Nothing here has been run on your server yet — you run them yourself in SSMS.


WHAT I FOUND IN THE CURRENT DATABASE
------------------------------------
- 10 tables: ElectionSettings (1 row = the current election), Courses, Partylists,
  Positions, Candidates, Voters, VoteTallies, RemovedVoters, Admins, DataProtectionKeys.
- Admin passwords were ALREADY stored as PBKDF2 hashes (100,000 rounds), never plain text.
- The app ALREADY used parameterized SQL for every value (no text pasted into queries).
- Votes are stored only as totals (VoteTallies) so no ballot can be traced to a student.
  The new history tables keep that rule: totals only.


SUMMARY OF CHANGES
------------------
Existing tables that are MODIFIED (columns added, nothing removed):
  ElectionSettings  + ElectionRunId (identifies each election run in the history)
                    + CreatedAt, ClosedAt
                    + status 'Scheduled' allowed (Draft → Scheduled → Open → Closed)
                    + check: voting closes after it opens
  Admins            + Email (unique), Role (Owner/Admin), AccountStatus
                      (Invited/Pending/Active/Disabled), EmailVerified, CreatedAt,
                      ApprovedBy, ApprovedAt, LastLoginAt
                    + check that PasswordHash is a hash (plain passwords are refused)
                    + your current 'admin' account becomes the Owner
  Partylists        + LogoUrl, + color format check, + no duplicate names
  Candidates        + no duplicate candidate name within one position, + index

NEW tables:
  AdminTokens                e-mail verification and password-reset codes
                             (hashed, 15-minute expiry, single use, 5 tries max)
  AppSettings                system colors, presentation options, front-page banner
  ElectionHistory            one row per completed election
  ElectionHistoryResults     final votes per candidate and abstain, rank, winner
  ElectionHistoryPartylists  party-list totals and positions won
  ElectionHistoryTurnout     eligible / voted per program, level and block/section
New views: vw_ElectionHistoryResults, vw_ElectionHistoryTurnout
New triggers: the 4 history tables refuse UPDATE and DELETE (write-once).

Why no separate "Elections" table with an ElectionId on every table?
  The app runs one election at a time; ElectionSettings already is that election.
  Adding ElectionId to Voters/Candidates/Votes would mean rewriting every table and
  query for no gain, because a reset clears them anyway. Instead, every completed
  election is copied into the history tables (keyed by ElectionRunId) when voting
  closes, and again checked before any reset. Resetting never touches the history.


ASSUMPTIONS AND DEPENDENCIES
----------------------------
- SQL Server 2016 SP1 or newer (SQL Server Express 2019/2022 is fine). Needed for
  CREATE OR ALTER and SESSION_CONTEXT.
- The database is called StiVotingDB and was created with Database\StiVotingDB.sql.
- You sign in to SSMS with an account that can ALTER tables and BACKUP the database
  (the Windows account that installed SQL Express can).
- Stop the voting app while you run the upgrade.
- The new app (v20) needs this upgrade. If you start v20 without it, the server window
  says "The database must be upgraded" and stops — nothing is changed.
- A NEW install doesn't need these files: Database\StiVotingDB.sql now includes them.


HOW TO RUN (in this order)
--------------------------
In SSMS: connect to your server (e.g. localhost\SQLEXPRESS), then for each file:
File > Open > File… > pick the file > press Execute (F5). Wait for "Query executed
successfully" at the bottom before opening the next one.

  1. 00-BACKUP-FIRST.sql   Makes a full backup and verifies it. Note the file path it prints.
  2. 01-UPGRADE.sql        Adds the columns, tables, checks and triggers. Safe to run again.
                           Read the Messages tab: any "NOTE:" line tells you about data
                           that needs fixing before one check can be added; fix it in the
                           app and run 01 again.
  3. 02-VALIDATE.sql       First result grid: every row should say OK.
                           The last message should say "History protection: OK".
  4. Start the app (Server\2-START-SERVER.bat).


VALIDATION QUERIES YOU CAN RUN ANY TIME
---------------------------------------
  -- Admin accounts and status (passwords shown as hashes)
  SELECT Username, Email, Role, AccountStatus, EmailVerified, LEFT(PasswordHash, 12) AS HashStart FROM dbo.Admins;

  -- Completed elections
  SELECT HistoryId, ElectionName, SchoolYear, ElectionDate, BallotsCast, EligibleVoters FROM dbo.ElectionHistory;

  -- Final results of one past election (change 1 to the HistoryId)
  SELECT * FROM dbo.vw_ElectionHistoryResults WHERE HistoryId = 1 ORDER BY PositionSort, RankNo;

  -- Export to CSV from SSMS: run the query above, right-click the results grid >
  -- "Save Results As…" > CSV. (The app also has a CSV button: Settings > History & data.)


ROLLBACK / BACKUP
-----------------
99-ROLLBACK.sql has three separate options (select only the part you need, then F5):
  A. Restore the backup from step 1 — undoes everything since the backup.
  B. Delete one archived election from the history (e.g. a test run).
  C. Remove the new tables and columns to go back to app v19.


IMPORTANT AFTER UPGRADING
-------------------------
- If your current election is still "Open" with a past date (e.g. your Oct 29 test),
  the app closes it as soon as it starts and saves it to the history. If that was only
  test data, remove it with 99-ROLLBACK.sql section B.
- Sign in as before (username admin), then Settings > My account: add your e-mail and
  change the default password. Password resets go to that e-mail.
- E-mail sending: fill in "Email" in appsettings.json (Gmail needs an App Password).
  Until then, codes appear in the server window (fine for testing only).
