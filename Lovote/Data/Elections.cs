using System.Data.Common;
using StiVoting.Api;

namespace StiVoting.Data;

/// <summary>The council's store, which also holds the admin accounts and shared settings (dbo tables).</summary>
public class Council : Store
{
    public Council(Func<DbConnection> connect, string seedDir, string legacyDir) : base(connect, seedDir, legacyDir) { }
}

/// <summary>One election in this server: the council (Id 0, tables dbo.*) or an organization (tables org{Id}.*).</summary>
public record Organization(int Id, string Name, string Details, Store Store, History History, Schedule Schedule);

/// <summary>
/// Every election, all inside StiVotingDB. The table dbo.Organizations lists them, and each organization's voters,
/// candidates and votes are in tables of its own (org1.Voters…), so one election can never read another's.
/// Admin accounts, e-mail and security settings are the council's and shared by all.
/// </summary>
public class Elections
{
    public const string Cookie = "sti_org", Header = "X-Election", Claim = "e";
    static readonly object?[] None = Array.Empty<object?>();
    readonly Func<DbConnection> _connect;
    readonly object _lock = new();
    volatile List<Organization> _all = new();

    public Council Council { get; }
    public IReadOnlyList<Organization> All => _all;
    public Organization? Find(int id) => _all.FirstOrDefault(o => o.Id == id);

    public Elections(Func<DbConnection> connect, Council council)
    {
        _connect = connect;
        Council = council;
        var history = new History(connect);
        var all = new List<Organization> { new(0, "Student Council", "", council, history, new Schedule(council, history)) };
        using var conn = connect();
        conn.Open();
        Store.Exec(conn, null, @"IF OBJECT_ID('dbo.Organizations', 'U') IS NULL CREATE TABLE dbo.Organizations (
            OrganizationId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Organizations PRIMARY KEY,
            OrganizationName NVARCHAR(60) NOT NULL CONSTRAINT UX_Organizations_Name UNIQUE,
            Details NVARCHAR(500) NOT NULL, CreatedAt DATETIME2(0) NOT NULL, CreatedBy NVARCHAR(50) NOT NULL)", None);
        var rows = new List<(int id, string name, string details)>();
        Store.Query(conn, "SELECT OrganizationId, OrganizationName, Details FROM dbo.Organizations ORDER BY OrganizationId", r => rows.Add((Store.Int(r, 0), Store.Str(r, 1), Store.Str(r, 2))));
        foreach (var o in rows)
        {
            // A broken organization is left out, so it can't stop the council's election from starting.
            try { all.Add(Open(o.id, o.name, o.details)); }
            catch (Exception e) { Console.WriteLine($"[organizations] {o.name} couldn't be loaded: {e.Message}"); }
        }
        _all = all;
    }

    static string Schema(int id) => "org" + id;

    /// <summary>Brings every election's voter list in line with the campus list and its conditions.</summary>
    public void SyncAll() { foreach (var o in _all) Sync(o); }

    /// <summary>Brings one election's voter list in line with the campus list and its conditions. Returns how many can vote.</summary>
    public int Sync(Organization o)
    {
        var (campus, courses) = Council.Read(db => (db.Students.ToList(), db.Courses.ToList()));
        return o.Store.Write(db => Roll.Sync(db, campus, courses, o.Id == 0));
    }

    Organization Open(int id, string name, string details)
    {
        var store = new Store(_connect, "", "", Schema(id));
        var history = new History(_connect, Schema(id));
        return new Organization(id, name, details, store, history, new Schedule(store, history));
    }

    /// <summary>Adds an organization: its row, its tables and its first data, all or nothing.</summary>
    public Organization Add(string name, string details, string by, Db first)
    {
        lock (_lock)
        {
            if (_all.Any(o => o.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) throw new ApiError(409, "There's already an organization with this name.");
            int id;
            try
            {
                using var conn = _connect();
                conn.Open();
                using var tx = conn.BeginTransaction();
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = "INSERT INTO dbo.Organizations (OrganizationName, Details, CreatedAt, CreatedBy) OUTPUT inserted.OrganizationId VALUES (@p0, @p1, SYSUTCDATETIME(), @p2)";
                    foreach (var (n, v) in new[] { ("@p0", name), ("@p1", details), ("@p2", by) })
                    {
                        var p = cmd.CreateParameter(); p.ParameterName = n; p.Value = v; cmd.Parameters.Add(p);
                    }
                    id = Convert.ToInt32(cmd.ExecuteScalar());
                }
                Store.Exec(conn, tx, $"CREATE SCHEMA {Schema(id)}", None);
                foreach (var sql in Ddl) Store.Exec(conn, tx, sql.Replace("dbo.", Schema(id) + "."), None);
                Store.Fill(conn, tx, Schema(id), first);
                tx.Commit();
            }
            catch (DbException e) { throw new ApiError(503, $"The organization wasn't added: {e.Message}"); }
            var o = Open(id, name, details);
            _all = _all.Append(o).ToList();
            return o;
        }
    }

    /// <summary>Backs up StiVotingDB, then removes the organization's tables. Returns the backup's file name.</summary>
    public string Delete(Organization o)
    {
        if (o.Id == 0) throw new ApiError(400, "The student council's election can't be deleted.");
        lock (_lock)
        {
            if (Find(o.Id) == null) throw new ApiError(404, "Organization not found.");
            return o.Store.Read(db =>   // holds its lock, so no ballot can arrive halfway
            {
                if (db.Election.Status is "Open" or "Scheduled") throw new ApiError(409, $"Voting in {o.Name} is open or scheduled. Close it first.");
                try
                {
                    using var conn = _connect();
                    conn.Open();
                    var file = $"{conn.Database}_before_deleting_{Schema(o.Id)}_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.bak";
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.CommandTimeout = 300;
                        cmd.CommandText = $"BACKUP DATABASE [{conn.Database}] TO DISK = N'{file}' WITH INIT, CHECKSUM, COPY_ONLY";
                        cmd.ExecuteNonQuery();
                    }
                    using var tx = conn.BeginTransaction();
                    foreach (var t in TableNames.Reverse()) Store.Exec(conn, tx, $"DROP TABLE {Schema(o.Id)}.{t}", None);
                    Store.Exec(conn, tx, $"DROP SCHEMA {Schema(o.Id)}", None);
                    Store.Exec(conn, tx, "DELETE FROM dbo.Organizations WHERE OrganizationId = @p0", new object?[] { o.Id });
                    tx.Commit();
                    _all = _all.Where(x => x.Id != o.Id).ToList();
                    return file;
                }
                catch (DbException e) { throw new ApiError(409, $"{o.Name} wasn't deleted: {e.Message}"); }
            });
        }
    }

    /// <summary>
    /// Which election a request is for. Signed-in voters: the one they signed in to. Admins: the one chosen on the
    /// Organizations page (cookie). Everyone else: the one the page names. The page also says which election it shows; if that
    /// differs, another tab switched, and nothing is done.
    /// </summary>
    public Organization Of(HttpContext ctx)
    {
        var path = ctx.Request.Path;
        bool present = path.StartsWithSegments("/api/present") && string.IsNullOrEmpty(ctx.Request.Query["k"]);
        var said = ctx.Request.Headers[Header].FirstOrDefault();
        if (path.StartsWithSegments("/api/admin") || present)
        {
            int id = int.TryParse(ctx.Request.Cookies[Cookie], out var n) ? n : 0;
            if (said != null && said != id.ToString()) throw new ApiError(412, "You switched to another election in another tab. This page will reload.");
            if (id != 0 && !Council.Read(db => db.Admins.Any(a => a.IsOwner && a.Status == "Active" && a.Username.Equals(ctx.User.Identity?.Name, StringComparison.OrdinalIgnoreCase))))
                throw new ApiError(403, "Only a Head Admin can open an organization's election.");
            return Find(id) ?? throw new ApiError(410, "That organization was deleted.");
        }
        if (path.StartsWithSegments("/api/voter") && ctx.User.IsInRole("voter"))
        {
            var mine = ctx.User.FindFirst(Claim)?.Value ?? "0";
            if (said != null && said != mine) throw new ApiError(401, "You signed in to another election in this browser. Please sign in again.");
            return Find(int.Parse(mine)) ?? throw new ApiError(401, "This election has been removed.");
        }
        return Find(int.TryParse(said, out var v) ? v : 0) ?? throw new ApiError(404, "This election doesn't exist anymore.");
    }

    // ---------------- An organization's own tables (same columns as StiVotingDB.sql, parents first) ----------------
    static readonly string[] TableNames =
    {
        "ElectionSettings", "Courses", "Partylists", "Positions", "Candidates", "Voters", "VoteTallies", "RemovedVoters", "AppSettings",
        "ElectionHistory", "ElectionHistoryResults", "ElectionHistoryPartylists", "ElectionHistoryTurnout",
    };

    static readonly string[] Ddl = new[]
    {
        @"CREATE TABLE dbo.ElectionSettings (SettingsId INT NOT NULL PRIMARY KEY CHECK (SettingsId = 1), ElectionName NVARCHAR(200) NOT NULL, SchoolYear NVARCHAR(50) NOT NULL,
            Campus NVARCHAR(100) NOT NULL, ElectionDate DATE NOT NULL, VotingOpens TIME(0) NOT NULL, VotingCloses TIME(0) NOT NULL,
            VotingStatus NVARCHAR(10) NOT NULL CHECK (VotingStatus IN (N'Draft', N'Scheduled', N'Open', N'Closed')), SchemaVersion INT NOT NULL, NextId INT NOT NULL, NextTicket INT NOT NULL,
            ElectionRunId UNIQUEIDENTIFIER NOT NULL, CreatedAt DATETIME2(0) NOT NULL, ClosedAt DATETIME2(0) NULL, CHECK (VotingCloses > VotingOpens))",
        @"CREATE TABLE dbo.Courses (CourseCode NVARCHAR(10) NOT NULL PRIMARY KEY, CourseName NVARCHAR(150) NOT NULL,
            Department NVARCHAR(30) NOT NULL CHECK (Department IN (N'College', N'Basic Education')), YearLevels NVARCHAR(30) NOT NULL, SortOrder INT NOT NULL)",
        @"CREATE TABLE dbo.Partylists (PartylistId INT NOT NULL PRIMARY KEY, PartylistName NVARCHAR(100) NOT NULL UNIQUE, ShortName NVARCHAR(20) NOT NULL,
            Color CHAR(7) NOT NULL CHECK (Color LIKE N'#[0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f][0-9A-Fa-f]'), Motto NVARCHAR(300) NOT NULL, LogoUrl NVARCHAR(300) NULL)",
        @"CREATE TABLE dbo.Positions (PositionId INT NOT NULL PRIMARY KEY, PositionName NVARCHAR(100) NOT NULL, PositionType NVARCHAR(20) NOT NULL CHECK (PositionType IN (N'Officer', N'Representative')),
            SortOrder INT NOT NULL, Department NVARCHAR(30) NULL, CourseCode NVARCHAR(10) NULL REFERENCES dbo.Courses (CourseCode), YearLevel INT NULL, Seats INT NOT NULL DEFAULT 1)",
        @"CREATE TABLE dbo.Candidates (CandidateId INT NOT NULL PRIMARY KEY, CandidateName NVARCHAR(150) NOT NULL, PositionId INT NOT NULL REFERENCES dbo.Positions (PositionId),
            PartylistId INT NULL REFERENCES dbo.Partylists (PartylistId), CourseCode NVARCHAR(10) NOT NULL REFERENCES dbo.Courses (CourseCode), YearLevel INT NOT NULL,
            Section NVARCHAR(10) NOT NULL, PhotoUrl NVARCHAR(300) NULL, Platform NVARCHAR(1000) NOT NULL, UNIQUE (PositionId, CandidateName))",
        @"CREATE TABLE dbo.Voters (VoterId CHAR(11) NOT NULL PRIMARY KEY, FullName NVARCHAR(150) NOT NULL, CourseCode NVARCHAR(10) NOT NULL REFERENCES dbo.Courses (CourseCode),
            Department NVARCHAR(30) NOT NULL, YearLevel INT NOT NULL, Section NVARCHAR(10) NOT NULL, CodeHash NVARCHAR(200) NOT NULL, CodeEncrypted NVARCHAR(MAX) NULL,
            HasVoted BIT NOT NULL, VotedAt DATETIME2(0) NULL, TicketNo NVARCHAR(20) NULL, LinkSentAt DATETIME2(0) NULL)",
        "CREATE UNIQUE INDEX UX_Voters_TicketNo ON dbo.Voters (TicketNo) WHERE TicketNo IS NOT NULL",
        @"CREATE TABLE dbo.VoteTallies (TallyId INT IDENTITY(1,1) NOT NULL PRIMARY KEY, PositionId INT NOT NULL REFERENCES dbo.Positions (PositionId),
            CandidateId INT NULL REFERENCES dbo.Candidates (CandidateId), VoteCount INT NOT NULL CHECK (VoteCount >= 0), UNIQUE (PositionId, CandidateId))",
        "CREATE TABLE dbo.RemovedVoters (VoterId CHAR(11) NOT NULL PRIMARY KEY, FullName NVARCHAR(150) NOT NULL, TicketNo NVARCHAR(20) NULL, VotedAt DATETIME2(0) NULL, RemovedAt DATETIME2(0) NOT NULL)",
        "CREATE TABLE dbo.AppSettings (SettingKey NVARCHAR(100) NOT NULL PRIMARY KEY, SettingValue NVARCHAR(MAX) NOT NULL)",
        @"CREATE TABLE dbo.ElectionHistory (HistoryId INT IDENTITY(1,1) NOT NULL PRIMARY KEY, ElectionRunId UNIQUEIDENTIFIER NOT NULL UNIQUE, ElectionName NVARCHAR(200) NOT NULL,
            SchoolYear NVARCHAR(50) NOT NULL, Campus NVARCHAR(100) NOT NULL, ElectionDate DATE NOT NULL, VotingOpens TIME(0) NOT NULL, VotingCloses TIME(0) NOT NULL, ClosedAt DATETIME2(0) NULL,
            ArchivedAt DATETIME2(0) NOT NULL, ArchivedBy NVARCHAR(50) NULL, EligibleVoters INT NOT NULL, BallotsCast INT NOT NULL)",
        @"CREATE TABLE dbo.ElectionHistoryResults (HistoryResultId INT IDENTITY(1,1) NOT NULL PRIMARY KEY, HistoryId INT NOT NULL REFERENCES dbo.ElectionHistory (HistoryId), PositionSort INT NOT NULL,
            PositionName NVARCHAR(100) NOT NULL, PositionType NVARCHAR(20) NOT NULL, Department NVARCHAR(30) NULL, Scope NVARCHAR(150) NOT NULL, EligibleVoters INT NOT NULL,
            CandidateName NVARCHAR(150) NULL, PartylistName NVARCHAR(100) NULL, PartylistColor CHAR(7) NULL, CourseCode NVARCHAR(10) NULL, YearLevel INT NULL, Votes INT NOT NULL, RankNo INT NULL, IsWinner BIT NOT NULL)",
        @"CREATE TABLE dbo.ElectionHistoryPartylists (HistoryId INT NOT NULL REFERENCES dbo.ElectionHistory (HistoryId), PartylistName NVARCHAR(100) NOT NULL, ShortName NVARCHAR(20) NOT NULL,
            Color CHAR(7) NOT NULL, Motto NVARCHAR(300) NOT NULL, CandidateCount INT NOT NULL, PositionsWon INT NOT NULL, TotalVotes INT NOT NULL, PRIMARY KEY (HistoryId, PartylistName))",
        @"CREATE TABLE dbo.ElectionHistoryTurnout (HistoryId INT NOT NULL REFERENCES dbo.ElectionHistory (HistoryId), Department NVARCHAR(30) NOT NULL, CourseCode NVARCHAR(10) NOT NULL,
            YearLevel INT NOT NULL, Section NVARCHAR(10) NOT NULL, Eligible INT NOT NULL, Voted INT NOT NULL, PRIMARY KEY (HistoryId, CourseCode, YearLevel, Section), CHECK (Voted <= Eligible))",
    }.Concat(TableNames.Where(t => t.StartsWith("ElectionHistory")).Select(t =>
        $"CREATE TRIGGER dbo.TR_{t}_ReadOnly ON dbo.{t} AFTER UPDATE, DELETE AS BEGIN RAISERROR(N'Election history is read-only.', 16, 1); ROLLBACK TRANSACTION; END")).ToArray();
}

/// <summary>Opens and closes every election on schedule.</summary>
public class ScheduleLoop : BackgroundService
{
    readonly Elections _all;
    public ScheduleLoop(Elections all) => _all = all;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            foreach (var o in _all.All)
                try { o.Schedule.Tick(); } catch (Exception ex) { Console.WriteLine($"[schedule] {o.Name}: {ex.Message}"); }
            try { await Task.Delay(TimeSpan.FromSeconds(10), stop); } catch (TaskCanceledException) { }
        }
    }
}
