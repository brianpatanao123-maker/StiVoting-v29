# Lovote Voting — Student Council Election (C# / ASP.NET Core)

A school election system with an Lovote blue-and-yellow theme. Students sign in with a Voter ID and
voting code, choose candidates (browsable by party-list), review, and get a participation ticket.
College and Basic Education (JHS/SHS) vote in **separate elections**: each sees only its own officers
plus its program's representative. Admins manage voters by department, program and level, set up
party-lists, positions and candidates, and watch turnout live.

## What you need

- **.NET 8 SDK** — https://dotnet.microsoft.com/download/dotnet/8.0 (`dotnet --version` should print 8.x)
- **Microsoft SQL Server 2022 Express** + **SQL Server Management Studio (SSMS)**
- Optional: **Visual Studio 2022** (with "ASP.NET and web development") or **VS Code**

## Database (Microsoft SQL Server)

1. In SSMS connect to `localhost\SQLEXPRESS`, open **`Database/StiVotingDB.sql`** and press **Execute**.
   It creates the database **StiVotingDB** with its tables, keys and two views (`vw_Results`, `vw_Turnout`).
2. The connection string is in `appsettings.json` → `ConnectionStrings:StiVotingDb`
   (default `Server=localhost\SQLEXPRESS;Database=StiVotingDB;Trusted_Connection=True;TrustServerCertificate=True;`).
3. Start the app. On first start it fills the empty tables from the class lists in `SeedData/`
   (or copies your data from the earlier file version in `App_Data/`, keeping Voter IDs and codes).
   The first build needs internet once to download the SQL Server driver (Microsoft.Data.SqlClient).

Votes are stored only as totals per candidate (`VoteTallies`), never per voter. Every change is saved
in one transaction; if SQL Server can't be reached the change is undone and the user sees an error.
Change data through the admin pages; if you edit rows in SSMS, restart the app.

## Hosting the election on your laptop (local network)

See **`Server/HOW-TO-SET-UP-THE-SERVER.txt`**. In short: install SQL Server Express, SSMS and the
.NET 8 SDK, run `Database/StiVotingDB.sql` in SSMS, run `Server/1-ALLOW-FIREWALL.bat` once as
administrator, then `Server/2-START-SERVER.bat`; voting computers open the address it shows
(e.g. `http://192.168.1.10:5080`). Admin pages only open on the laptop itself.

## How to run

**LoVote shortcut (easiest):** double-click the **LoVote** icon (white tile, blue logo) on the
desktop or in this folder. A black window opens and starts the server, then the admin sign-in
opens in your browser by itself. **Close that black window to stop the server.** If the server is
already running (even with no window), the icon opens the admin sign-in and a small window that
says so: press **S** there to stop the server, or close it to leave the server running.
Both windows list the **voter link for every connected network** (Wi-Fi, cable, Mobile hotspot),
e.g. `Wi-Fi  http://192.168.1.10:5080`. Type the one for the voting computers' network into their browser.

- No icon yet, or you moved/copied the folder? Double-click `Server/4-MAKE-DESKTOP-SHORTCUT.bat`
  once. It puts `LoVote.lnk` on the desktop and in this folder (icon: `wwwroot/img/lovote-app.ico`).
- The icon runs `Server/2-START-SERVER.bat`, so you can also double-click that file directly.

**More than one election:** **Elections** in the admin menu (the Organizations page) lists every election in the system with its
party-lists. A Head Admin adds one with **Add election** and switches between them there. Everything runs in the one
server window, on port 5080, inside StiVotingDB: the table `dbo.Organizations` lists them, and each has tables of its own
(`org1.Voters`, `org1.Candidates`...). Voters use the link shown on that page (`http://.../?e=1`).
**Delete** saves a `.bak` of StiVotingDB in SQL Server's Backup folder first.

**Passwords and keys:** never write them in `appsettings.json`. Set e-mail, Google and Microsoft in **Settings** (saved encrypted in SQL Server),
or use `appsettings.Production.json`, which `.gitignore` keeps off GitHub along with student lists, uploads, e-mails and backups.
Submit with Git or GitHub Desktop: the website's drag-and-drop upload ignores `.gitignore`.

**Visual Studio 2022:** open `StiVoting.csproj`, press **F5**.
**Command line:** `cd StiVoting` then `dotnet run`.

Then open the address shown in the console (http://localhost:5080, or :5000 if Visual Studio picks that).
Keep the console window open while using the site.

| Who | Address |
|---|---|
| Students (voters) | `http://localhost:5080` |
| Admin | `http://localhost:5080/admin/login.html` — `admin` and the password the server window shows on the very first start |

The first start takes a few seconds while it creates voting codes for every student.

## Starting data (your class lists)

On first run the voter register is built from the class lists in **`SeedData/`**
(BSAIS, BSBAOM, BSCPE, BSHM, BSIT, BSTM, jhs-shs — 1,896 students):

- **College** (1,339): BSIT, BSCpE, BSBAOM, BSAIS, BSHM, BSTM — levels 1st–4th Year, grouped by **block**.
  The level in the class list is year + semester: `1Y1` = 1st year 1st sem → **Block A-101**,
  `2Y1` → A-201, `4Y2` = 4th year 2nd sem → A-402.
- **Basic Education** (557): JHS Grades 7–10; SHS Grades 11–12 — STEM, ABM, HUMSS, ASSH, BE, ICT, MAWD.

Every student gets a **Voter ID** (College `02000100001…`, Basic Ed `02000200001…`) and a **voting code**.
The sign-in page already shows `02000`, so students type only the rest.

**No party-lists or candidates are included.** Add them in Admin → Positions & candidates.
Positions are pre-made for both departments, with separate titles: **College President**, College Vice
President… and **High School President**, High School Vice President… (Secretary, Treasurer, Auditor, PRO),
plus one representative per program. Voting starts as **Not yet open**; it can only be opened
once every position has at least one candidate (or you delete the positions you don't need).

### Giving students their Voter ID and code
Admin → **Voters** → choose a department / program / level → **Show codes** → **Export CSV with codes**.
The CSV opens in Excel; print it or cut it into slips.

### Using different class lists
Replace the files in `SeedData/` (.xls, .xlsx or .csv with NAME | PROGRAM | LEVEL), empty the
database (drop StiVotingDB and run the script again), and start the app. Or keep the current data and use **Import Excel** (below).

**Reset all data:** stop the app, in SSMS delete the database StiVotingDB, run `Database/StiVotingDB.sql` again, start the app (fresh Voter IDs and codes are generated).

## Importing voters from Excel

Admin → **Voters** → **Import Excel**. Accepts **.xls**, **.xlsx** or **.csv**.

- The registrar's class lists work as they are: **NAME, PROGRAM, LEVEL**.
- Optional columns: **VOTER ID** (or Student Number), **BLOCK / SECTION** (e.g. A-101), **VOTING CODE**.
- Students without a Voter ID get a new one; blank codes are generated.
- Students already registered (same Voter ID, or same name + program) are skipped, so re-importing
  the same list doesn't create duplicates. Tick **Update existing students' details** to update them
  (only those who haven't voted).
- **Check file** shows a preview and lists rows with problems (unknown program, level that doesn't
  fit the program, duplicates…). Nothing is saved until you click **Import**.

## Pages

| Page | File |
|---|---|
| Voter sign-in | `wwwroot/index.html` |
| Choose candidates | `wwwroot/ballot.html` |
| Review ballot | `wwwroot/review.html` |
| Voting receipt | `wwwroot/receipt.html` |
| Admin sign-in | `wwwroot/admin/login.html` |
| Analytics (turnout by department/program/level, results, print) | `wwwroot/admin/overview.html` |
| Voter register (filters, codes, import, CSV export) | `wwwroot/admin/voters.html` |
| Party-lists, positions & candidates | `wwwroot/admin/candidates.html` |

## Project structure

```
StiVoting/
├─ Program.cs            app setup, cookie login, error handling
├─ Api/VoterApi.cs       voter login, ballot, submit vote, receipt
├─ Api/AdminApi.cs       overview, voters, positions, party-lists, candidates
├─ Api/ImportApi.cs      Excel/CSV voter import
├─ Data/Models.cs        data classes + rules (departments, levels, eligibility, Voter IDs)
├─ Data/Roster.cs        programs list and class-list reading rules
├─ Data/Seed.cs          builds the starting register from SeedData/
├─ Data/XlsReader.cs     reads old Excel .xls files (built-in, no packages)
├─ Data/SheetReader.cs   reads .xlsx and .csv
├─ Data/Store.cs         SQL Server storage (load, save in one transaction)
├─ Data/SqlServer.cs     SQL Server connection
├─ Data/SqlKeys.cs       encryption keys stored in SQL Server
├─ Data/CodeVault.cs     encrypted voting codes (so admins can view them)
├─ Data/Security.cs      PBKDF2 hashing, login throttling
├─ Database/StiVotingDB.sql  script that creates the SQL Server database
├─ Server/               start / firewall / backup scripts and the setup guide
├─ SeedData/             the class lists
└─ wwwroot/              HTML, CSS, JS
```

## Voting rules and security

- **One student, one ballot.** The server checks, validates and records the ballot in one locked step;
  a second submit is rejected.
- **Separate elections.** College students only see College positions; JHS/SHS only see Basic
  Education positions. The server also rejects any choice outside the student's ballot.
- **Ballot secrecy.** Votes are stored without any Voter ID, in random order. Admins see only who
  participated and the totals.
- **Removing a student who voted** takes them off the register, but their vote stays counted (it
  can't be traced). If the same Voter ID is added back, it returns as Voted.
- **Codes and passwords** are checked against PBKDF2-SHA256 hashes; voting codes are also kept
  encrypted (keys in the SQL table `DataProtectionKeys`) so admins can view them. Five wrong attempts lock a login for 5 minutes.
- **Ballot lock.** While voting is open, positions, party-lists and candidates can't be edited.

## Changing programs

Programs and their levels are in `Data/Roster.cs` (`DefaultCourses`); they're copied into the Courses table when the database is first filled.

## v20 (November 2026)

- **Database upgrade required** — see `Database/upgrades/upgrade-2026-11/README-DATABASE.txt` (run 00 → 01 → 02 in SSMS).
- Admins sign in with e-mail. New admins join by invitation only: an Owner enters their e-mail in Settings → Admins, they get a one-time link (valid 7 days) and create their account with that e-mail. Forgot password sends a reset code. Configure SMTP in `appsettings.json` → `Email`.
- Voting follows the schedule (Draft → Scheduled → Open → Closed). There is no "open now" or "reopen"; admins can only end voting early.
- Completed elections are saved to the election history (CSV export) and survive every reset.
- Settings sections: Election, Appearance (dark mode, system colors, front-page banner), Presentation (options + shareable link), Administrators, My account, History & data.
- Party-list logos, drag-and-drop photo uploads, new voter front page, smooth scrolling (Lenis) and entrance animations (GSAP) served from `wwwroot/vendor` (works offline).

## v22 (November 2026)

- No database changes (new settings use the existing AppSettings table).
- Admin dashboard (/admin/) with Search, Presentation, Election, Analytics, Turnout Program and History and Data; Analytics is /admin/overview.html.
- Grouped sidebar (Navigation / Settings), global search (Ctrl+K).
- Settings → Email Settings (SMTP saved in the app, password encrypted, test e-mail), Security Settings (lockout, idle sign-out, sign out everyone, Google / Microsoft sign-in setup).
- Google / Microsoft sign-in: OpenID Connect with PKCE; only for e-mails that already have admin access. Redirect URIs are shown in Security Settings.
- Searchable Program dropdown and database-driven Block / Section dropdowns in the voter and candidate forms.
