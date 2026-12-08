using System.Data.Common;
using System.Globalization;
using System.Text.Json;

namespace StiVoting.Data;

/// <summary>
/// The election database, stored in SQL Server (database StiVotingDB, see Database/StiVotingDB.sql).
///
/// The app keeps a copy of the data in memory for fast pages, and every change is saved to SQL Server
/// inside one transaction before the request finishes. All writes run inside one lock, so two ballots
/// can never be recorded for the same voter. If saving fails, the copy in memory is reloaded from
/// SQL Server and the request reports the error — nothing half-saved is kept.
///
/// Votes are saved only as totals per candidate (table VoteTallies), never as individual ballots,
/// so nobody can match a voter to their choices.
///
/// Edit data through the admin pages. If you change rows directly in SSMS, restart the app.
/// </summary>
public class Store
{
    readonly Func<DbConnection> _connect;
    readonly string _s;
    readonly Table[] _tables;
    readonly object _lock = new();
    Db _db = new();
    readonly Dictionary<string, Dictionary<string, object?[]>> _saved = new();

    public Store(Func<DbConnection> connect, string seedDir, string legacyDir, string schema = "dbo")
    {
        _connect = connect;
        _s = schema;   // an organization's tables (org1…); admin accounts exist only in dbo
        _tables = schema == "dbo" ? Tables : Tables.Where(t => t.Name is not ("Admins" or "Students")).ToArray();   // admins and the campus list exist only in dbo
        lock (_lock)
        {
            var (db, hasData) = Load();
            if (!hasData)
            {
                // Empty database: bring over the data from the earlier file version, or start from the class lists.
                if (_s != "dbo") throw new InvalidOperationException("its election settings row is missing");
                db = FromLegacyFile(legacyDir) ?? Seed.Create(seedDir);
                db.Version = Seed.Version;
                _db = db;
                _saved.Clear();               // nothing in SQL yet → everything gets inserted
                Persist();
                Console.WriteLine($"[sql] Database filled: {db.Voters.Count} voters, {db.Positions.Count} positions, {db.Candidates.Count} candidates.");
            }
            else
            {
                _db = db;
                Snapshot();
                if (_db.Version < Seed.Version)
                {
                    Seed.Upgrade(_db);
                    Persist();
                    Console.WriteLine("[sql] Database updated to the latest rules.");
                }
                Console.WriteLine($"[sql] Loaded from SQL Server: {_db.Voters.Count} voters, {_db.Votes.Count} votes recorded.");
            }
            // Campus list (Dec 2026): starts as a copy of the council's voter register, codes included.
            if (_s == "dbo" && _db.Students.Count == 0 && _db.Voters.Count > 0)
            {
                foreach (var v in _db.Voters)
                    _db.Students.Add(new Voter { StudentNo = v.StudentNo, Name = v.Name, Course = v.Course, Dept = v.Dept, Year = v.Year, Section = v.Section, CodeHash = v.CodeHash, CodeEnc = v.CodeEnc, Email = Roll.SchoolEmail(v.Name, v.StudentNo) });
                Persist();
                Console.WriteLine($"[sql] Campus student list created from the voter register: {_db.Students.Count} students.");
            }
            // There must always be one active Owner who can approve other admins.
            if (!_db.Admins.Any(a => a.IsOwner && a.Status == "Active") && _db.Admins.Count > 0)
            {
                var first = _db.Admins.OrderBy(a => a.Username == Seed.DemoAdminUser ? 0 : 1).ThenBy(a => a.Username).First();
                first.Role = "Owner"; first.Status = "Active";
                Persist();
            }
        }
    }

    public T Read<T>(Func<Db, T> query)
    {
        lock (_lock) return query(_db);
    }

    /// <summary>Validate first, then change. The change is saved to SQL Server before this returns.</summary>
    public T Write<T>(Func<Db, T> change)
    {
        lock (_lock)
        {
            // Copy of the data before the change, put back if saving fails (so a vote that
            // wasn't saved is never shown as counted, and the student can simply try again).
            var before = JsonSerializer.SerializeToUtf8Bytes(_db);
            var result = change(_db);
            try
            {
                Persist();
            }
            catch (Exception ex)
            {
                _db = JsonSerializer.Deserialize<Db>(before)!;
                Console.WriteLine($"[sql] SAVE FAILED, change undone: {ex.Message}");
                throw new ApiError(503, "Couldn't save to the database. Check that SQL Server is running, then try again.");
            }
            return result;
        }
    }

    /// <summary>
    /// Changes an admin's username, which is the table key. Done with one UPDATE because the usual
    /// insert-then-delete would clash with the unique e-mail index. Their e-mail codes are dropped
    /// (the foreign key has no ON UPDATE CASCADE); a new code can always be requested.
    /// </summary>
    public void RenameAdmin(string from, string to)
    {
        lock (_lock)
        {
            using (var conn = _connect())
            {
                conn.Open();
                using var tx = conn.BeginTransaction();
                Exec(conn, tx, "DELETE FROM dbo.AdminTokens WHERE Username = @p0", new object?[] { from });
                Exec(conn, tx, "UPDATE dbo.Admins SET Username = @p0 WHERE Username = @p1", new object?[] { to, from });
                tx.Commit();
            }
            _db.Admins.First(a => a.Username == from).Username = to;
            Snapshot();   // memory now matches SQL Server again
        }
    }

    // =====================================================================
    // Table layout (matches Database/StiVotingDB.sql)
    // =====================================================================
    sealed record Table(string Name, string[] Cols, int KeyCount, Func<Db, IEnumerable<object?[]>> Rows);

    static readonly Table[] Tables =
    {
        new("ElectionSettings",
            new[] { "SettingsId", "ElectionName", "SchoolYear", "Campus", "ElectionDate", "VotingOpens", "VotingCloses", "VotingStatus", "SchemaVersion", "NextId", "NextTicket", "ElectionRunId", "CreatedAt", "ClosedAt" }, 1,
            db => new[] { new object?[] { 1, db.Election.Name, db.Election.SchoolYear, db.Election.Campus, ToDate(db.Election.Date), ToTime(db.Election.Opens, 8), ToTime(db.Election.Closes, 17), db.Election.Status, db.Version, db.NextId, db.NextTicket, db.Election.RunId, db.Election.CreatedAt, db.Election.ClosedAt } }),
        new("Courses",
            new[] { "CourseCode", "CourseName", "Department", "YearLevels", "SortOrder" }, 1,
            db => db.Courses.Select((c, i) => new object?[] { c.Code, c.Name, c.Dept, string.Join(",", c.Years), i + 1 })),
        new("Partylists",
            new[] { "PartylistId", "PartylistName", "ShortName", "Color", "Motto", "LogoUrl" }, 1,
            db => db.Partylists.Select(p => new object?[] { p.Id, p.Name, p.Short, p.Color, p.Motto, p.Logo })),
        new("Positions",
            new[] { "PositionId", "PositionName", "PositionType", "SortOrder", "Department", "CourseCode", "YearLevel", "Seats" }, 1,
            db => db.Positions.Select(p => new object?[] { p.Id, p.Name, p.Type, p.Order, p.Dept, p.Course, p.Year, p.Seats })),
        new("Candidates",
            new[] { "CandidateId", "CandidateName", "PositionId", "PartylistId", "CourseCode", "YearLevel", "Section", "PhotoUrl", "Platform" }, 1,
            db => db.Candidates.Select(c => new object?[] { c.Id, c.Name, c.PositionId, c.PartylistId, c.Course, c.Year, c.Section, c.Photo, c.Platform })),
        new("Voters",
            new[] { "VoterId", "FullName", "CourseCode", "Department", "YearLevel", "Section", "CodeHash", "CodeEncrypted", "HasVoted", "VotedAt", "TicketNo", "LinkSentAt" }, 1,
            db => db.Voters.Select(v => new object?[] { v.StudentNo, v.Name, v.Course, v.Dept, v.Year, v.Section, v.CodeHash, v.CodeEnc, v.HasVoted, v.VotedAt, v.Ticket, v.LinkSentAt })),
        new("Students",
            new[] { "VoterId", "FullName", "CourseCode", "Department", "YearLevel", "Section", "Email", "CodeHash", "CodeEncrypted" }, 1,
            db => db.Students.Select(v => new object?[] { v.StudentNo, v.Name, v.Course, v.Dept, v.Year, v.Section, v.Email, v.CodeHash, v.CodeEnc })),
        new("VoteTallies",
            new[] { "PositionId", "CandidateId", "VoteCount" }, 2,
            db => db.Votes.GroupBy(v => (v.PositionId, v.CandidateId)).Select(g => new object?[] { g.Key.PositionId, g.Key.CandidateId, g.Count() })),
        new("RemovedVoters",
            new[] { "VoterId", "FullName", "TicketNo", "VotedAt", "RemovedAt" }, 1,
            db => db.RemovedVoted.Select(r => new object?[] { r.StudentNo, r.Name, r.Ticket, r.VotedAt, r.RemovedAt })),
        new("Admins",
            new[] { "Username", "FullName", "PasswordHash", "Email", "Role", "AccountStatus", "EmailVerified", "CreatedAt", "ApprovedBy", "ApprovedAt", "LastLoginAt" }, 1,
            db => db.Admins.Select(a => new object?[] { a.Username, a.Name, a.PasswordHash, a.Email, a.Role, a.Status, a.EmailVerified, a.CreatedAt, a.ApprovedBy, a.ApprovedAt, a.LastLoginAt })),
        new("AppSettings",
            new[] { "SettingKey", "SettingValue" }, 1,
            db => db.Settings.Select(kv => new object?[] { kv.Key, kv.Value })),
    };

    // =====================================================================
    // Saving: compare with what's in SQL Server and send only the differences
    // =====================================================================
    void Persist()
    {
        var current = _tables.ToDictionary(t => t.Name, t => Index(t, _db));
        using var conn = _connect();
        conn.Open();
        using var tx = conn.BeginTransaction();

        // Inserts and updates: parents first (courses → positions → candidates → tallies).
        foreach (var t in _tables)
        {
            var before = _saved.GetValueOrDefault(t.Name) ?? new();
            foreach (var (key, row) in current[t.Name])
            {
                if (!before.TryGetValue(key, out var old)) Exec(conn, tx, InsertSql(t, _s), row);
                else if (!SameRow(old, row)) Exec(conn, tx, UpdateSql(t, row, _s), row[t.KeyCount..].Concat(row[..t.KeyCount]).ToArray());
            }
        }
        // Deletes: children first (tallies → candidates → positions → party-lists).
        foreach (var t in _tables.Reverse())
        {
            var before = _saved.GetValueOrDefault(t.Name) ?? new();
            foreach (var (key, row) in before)
                if (!current[t.Name].ContainsKey(key)) Exec(conn, tx, DeleteSql(t, row, _s), row[..t.KeyCount]);
        }

        tx.Commit();
        foreach (var (name, rows) in current) _saved[name] = rows;
    }

    /// <summary>First data of a new organization, inside the transaction that creates its tables.</summary>
    internal static void Fill(DbConnection conn, DbTransaction tx, string schema, Db db)
    {
        foreach (var t in Tables.Where(t => t.Name is not ("Admins" or "Students")))
            foreach (var row in t.Rows(db)) Exec(conn, tx, InsertSql(t, schema), row);
    }

    void Snapshot()
    {
        _saved.Clear();
        foreach (var t in _tables) _saved[t.Name] = Index(t, _db);
    }

    static Dictionary<string, object?[]> Index(Table t, Db db)
    {
        var map = new Dictionary<string, object?[]>();
        foreach (var row in t.Rows(db))
            map[string.Join("\u001f", row[..t.KeyCount].Select(Canon))] = row;
        return map;
    }

    static bool SameRow(object?[] a, object?[] b)
    {
        for (int i = 0; i < a.Length; i++) if (Canon(a[i]) != Canon(b[i])) return false;
        return true;
    }

    static string Canon(object? v) => v switch
    {
        null => "∅",
        DateTime d => d.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
        TimeSpan ts => ts.ToString(@"hh\:mm", CultureInfo.InvariantCulture),
        bool b => b ? "1" : "0",
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => v.ToString() ?? "",
    };

    // A key that is empty (the Abstain tally's CandidateId) is matched with IS NULL; others with = (uses the index).
    static string Where(Table t, object?[] row, int firstParam) =>
        string.Join(" AND ", t.Cols[..t.KeyCount].Select((c, i) => row[i] is null ? $"{c} IS NULL" : $"{c} = @p{firstParam + i}"));

    static string InsertSql(Table t, string s) =>
        $"INSERT INTO {s}.{t.Name} ({string.Join(", ", t.Cols)}) VALUES ({string.Join(", ", t.Cols.Select((_, i) => $"@p{i}"))})";

    static string UpdateSql(Table t, object?[] row, string s)
    {
        var sets = t.Cols[t.KeyCount..].Select((c, i) => $"{c} = @p{i}");
        return $"UPDATE {s}.{t.Name} SET {string.Join(", ", sets)} WHERE {Where(t, row, t.Cols.Length - t.KeyCount)}";
    }

    static string DeleteSql(Table t, object?[] row, string s) => $"DELETE FROM {s}.{t.Name} WHERE {Where(t, row, 0)}";

    internal static void Exec(DbConnection conn, DbTransaction? tx, string sql, object?[] values)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i] is null && !sql.Contains($"@p{i}")) continue;   // key matched with IS NULL
            var p = cmd.CreateParameter();
            p.ParameterName = $"@p{i}";
            p.Value = values[i] ?? DBNull.Value;
            cmd.Parameters.Add(p);
        }
        cmd.ExecuteNonQuery();
    }

    // =====================================================================
    // Loading
    // =====================================================================
    (Db db, bool hasData) Load()
    {
        var db = new Db();
        using var conn = _connect();
        conn.Open();

        bool hasSettings = false;
        if (_s == "dbo") CheckSchema(conn);
        // Positions with more than one winner (added Nov 2026): add the column to older databases.
        if (_s == "dbo") Exec(conn, null, "IF COL_LENGTH('dbo.Positions', 'Seats') IS NULL ALTER TABLE dbo.Positions ADD Seats INT NOT NULL CONSTRAINT DF_Positions_Seats DEFAULT 1", Array.Empty<object?>());
        // Campus list and e-mailed voting links (Dec 2026): add them to older databases. Nothing existing changes.
        Exec(conn, null, $"IF COL_LENGTH('{_s}.Voters', 'LinkSentAt') IS NULL ALTER TABLE {_s}.Voters ADD LinkSentAt DATETIME2(0) NULL", Array.Empty<object?>());
        if (_s == "dbo") Exec(conn, null, StudentsDdl, Array.Empty<object?>());
        Query(conn, $"SELECT ElectionName, SchoolYear, Campus, ElectionDate, VotingOpens, VotingCloses, VotingStatus, SchemaVersion, NextId, NextTicket, ElectionRunId, CreatedAt, ClosedAt FROM {_s}.ElectionSettings WHERE SettingsId = 1", r =>
        {
            hasSettings = true;
            db.Election = new Election
            {
                Name = Str(r, 0), SchoolYear = Str(r, 1), Campus = Str(r, 2),
                Date = DateText(r.GetValue(3)), Opens = TimeText(r.GetValue(4)), Closes = TimeText(r.GetValue(5)), Status = Str(r, 6),
                RunId = Str(r, 10).ToLowerInvariant(), CreatedAt = Utc(r.GetValue(11)) ?? DateTime.UtcNow, ClosedAt = Utc(r.GetValue(12)),
            };
            db.Version = Int(r, 7); db.NextId = Int(r, 8); db.NextTicket = Int(r, 9);
        });
        if (!hasSettings) return (db, false);

        Query(conn, $"SELECT CourseCode, CourseName, Department, YearLevels FROM {_s}.Courses ORDER BY SortOrder", r =>
            db.Courses.Add(new Course
            {
                Code = Str(r, 0), Name = Str(r, 1), Dept = Str(r, 2),
                Years = Str(r, 3).Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => int.Parse(x.Trim(), CultureInfo.InvariantCulture)).ToList(),
            }));
        Query(conn, $"SELECT PartylistId, PartylistName, ShortName, Color, Motto, LogoUrl FROM {_s}.Partylists ORDER BY PartylistId", r =>
            db.Partylists.Add(new Partylist { Id = Int(r, 0), Name = Str(r, 1), Short = Str(r, 2), Color = Str(r, 3).Trim(), Motto = Str(r, 4), Logo = StrN(r, 5) }));
        Query(conn, $"SELECT PositionId, PositionName, PositionType, SortOrder, Department, CourseCode, YearLevel, Seats FROM {_s}.Positions ORDER BY SortOrder, PositionId", r =>
            db.Positions.Add(new Position { Id = Int(r, 0), Name = Str(r, 1), Type = Str(r, 2), Order = Int(r, 3), Dept = StrN(r, 4), Course = StrN(r, 5), Year = IntN(r, 6), Seats = Int(r, 7) }));
        Query(conn, $"SELECT CandidateId, CandidateName, PositionId, PartylistId, CourseCode, YearLevel, Section, PhotoUrl, Platform FROM {_s}.Candidates ORDER BY CandidateId", r =>
            db.Candidates.Add(new Candidate { Id = Int(r, 0), Name = Str(r, 1), PositionId = Int(r, 2), PartylistId = IntN(r, 3), Course = Str(r, 4), Year = Int(r, 5), Section = Str(r, 6), Photo = StrN(r, 7), Platform = Str(r, 8) }));
        Query(conn, $"SELECT VoterId, FullName, CourseCode, Department, YearLevel, Section, CodeHash, CodeEncrypted, HasVoted, VotedAt, TicketNo, LinkSentAt FROM {_s}.Voters", r =>
            db.Voters.Add(new Voter
            {
                StudentNo = Str(r, 0).Trim(), Name = Str(r, 1), Course = Str(r, 2), Dept = Str(r, 3), Year = Int(r, 4), Section = Str(r, 5),
                CodeHash = Str(r, 6), CodeEnc = StrN(r, 7), HasVoted = Convert.ToBoolean(r.GetValue(8), CultureInfo.InvariantCulture), VotedAt = Utc(r.GetValue(9)), Ticket = StrN(r, 10), LinkSentAt = Utc(r.GetValue(11)),
            }));
        if (_s == "dbo") Query(conn, "SELECT VoterId, FullName, CourseCode, Department, YearLevel, Section, Email, CodeHash, CodeEncrypted FROM dbo.Students", r =>
            db.Students.Add(new Voter { StudentNo = Str(r, 0).Trim(), Name = Str(r, 1), Course = Str(r, 2), Dept = Str(r, 3), Year = Int(r, 4), Section = Str(r, 5), Email = StrN(r, 6), CodeHash = Str(r, 7), CodeEnc = StrN(r, 8) }));
        Query(conn, $"SELECT PositionId, CandidateId, VoteCount FROM {_s}.VoteTallies", r =>
        {
            int pos = Int(r, 0), n = Int(r, 2); int? cand = IntN(r, 1);
            for (int i = 0; i < n; i++) db.Votes.Add(new Vote { PositionId = pos, CandidateId = cand });
        });
        Query(conn, $"SELECT VoterId, FullName, TicketNo, VotedAt, RemovedAt FROM {_s}.RemovedVoters", r =>
            db.RemovedVoted.Add(new RemovedVoter { StudentNo = Str(r, 0).Trim(), Name = Str(r, 1), Ticket = StrN(r, 2), VotedAt = Utc(r.GetValue(3)), RemovedAt = Utc(r.GetValue(4)) ?? DateTime.UtcNow }));
        if (_s == "dbo") Query(conn, "SELECT Username, FullName, PasswordHash, Email, Role, AccountStatus, EmailVerified, CreatedAt, ApprovedBy, ApprovedAt, LastLoginAt FROM dbo.Admins", r =>
            db.Admins.Add(new Admin
            {
                Username = Str(r, 0), Name = Str(r, 1), PasswordHash = Str(r, 2), Email = StrN(r, 3), Role = Str(r, 4), Status = Str(r, 5),
                EmailVerified = Convert.ToBoolean(r.GetValue(6), CultureInfo.InvariantCulture), CreatedAt = Utc(r.GetValue(7)) ?? DateTime.UtcNow,
                ApprovedBy = StrN(r, 8), ApprovedAt = Utc(r.GetValue(9)), LastLoginAt = Utc(r.GetValue(10)),
            }));
        Query(conn, $"SELECT SettingKey, SettingValue FROM {_s}.AppSettings", r => db.Settings[Str(r, 0)] = Str(r, 1));
        db.Election.Days = (db.Settings.GetValueOrDefault(Schedule.DaysKey) ?? db.Election.Date).Split(',').ToList();
        return (db, true);
    }

    internal const string StudentsDdl = @"IF OBJECT_ID('dbo.Students', 'U') IS NULL CREATE TABLE dbo.Students (
        VoterId CHAR(11) NOT NULL CONSTRAINT PK_Students PRIMARY KEY, FullName NVARCHAR(150) NOT NULL,
        CourseCode NVARCHAR(10) NOT NULL CONSTRAINT FK_Students_Courses REFERENCES dbo.Courses (CourseCode),
        Department NVARCHAR(30) NOT NULL, YearLevel INT NOT NULL, Section NVARCHAR(10) NOT NULL, Email NVARCHAR(254) NULL,
        CodeHash NVARCHAR(200) NOT NULL, CodeEncrypted NVARCHAR(MAX) NULL)";

    /// <summary>Stops with a clear message when the database hasn't been upgraded for this version of the app.</summary>
    static void CheckSchema(DbConnection conn)
    {
        string[] probes =
        {
            "SELECT ElectionRunId, CreatedAt, ClosedAt FROM dbo.ElectionSettings WHERE 1 = 0",
            "SELECT Email, Role, AccountStatus, EmailVerified, CreatedAt, ApprovedBy, ApprovedAt, LastLoginAt FROM dbo.Admins WHERE 1 = 0",
            "SELECT LogoUrl FROM dbo.Partylists WHERE 1 = 0",
            "SELECT SettingKey, SettingValue FROM dbo.AppSettings WHERE 1 = 0",
            "SELECT TokenId FROM dbo.AdminTokens WHERE 1 = 0",
            "SELECT HistoryId FROM dbo.ElectionHistory WHERE 1 = 0",
            "SELECT HistoryId FROM dbo.ElectionHistoryResults WHERE 1 = 0",
            "SELECT HistoryId FROM dbo.ElectionHistoryPartylists WHERE 1 = 0",
            "SELECT HistoryId FROM dbo.ElectionHistoryTurnout WHERE 1 = 0",
        };
        foreach (var sql in probes)
        {
            try { Query(conn, sql, _ => { }); }
            catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number is 207 or 208)   // a column or table is missing; a slow server is not an old database
            {
                throw new SchemaOutdatedException($"The database needs the November 2026 upgrade ({ex.Message.Split('\n')[0]}).");
            }
        }
    }

    /// <summary>Runs a SELECT. Values are always passed as parameters @p0, @p1… (never pasted into the SQL text).</summary>
    internal static void Query(DbConnection conn, string sql, Action<DbDataReader> each, params object?[] args)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        for (int i = 0; i < args.Length; i++)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = $"@p{i}";
            p.Value = args[i] ?? DBNull.Value;
            cmd.Parameters.Add(p);
        }
        using var r = cmd.ExecuteReader();
        while (r.Read()) each(r);
    }

    internal static string Str(DbDataReader r, int i) => r.IsDBNull(i) ? "" : Convert.ToString(r.GetValue(i), CultureInfo.InvariantCulture) ?? "";
    internal static string? StrN(DbDataReader r, int i) => r.IsDBNull(i) ? null : Convert.ToString(r.GetValue(i), CultureInfo.InvariantCulture);
    internal static int Int(DbDataReader r, int i) => Convert.ToInt32(r.GetValue(i), CultureInfo.InvariantCulture);
    internal static int? IntN(DbDataReader r, int i) => r.IsDBNull(i) ? null : Convert.ToInt32(r.GetValue(i), CultureInfo.InvariantCulture);

    internal static DateTime? Utc(object v) => v switch
    {
        DBNull or null => null,
        DateTime d => DateTime.SpecifyKind(d, DateTimeKind.Utc),
        _ => DateTime.SpecifyKind(DateTime.Parse(Convert.ToString(v, CultureInfo.InvariantCulture)!, CultureInfo.InvariantCulture), DateTimeKind.Utc),
    };

    internal static DateTime ToDate(string s) =>
        DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : DateTime.Today;

    internal static TimeSpan ToTime(string s, int fallbackHour) =>
        TimeSpan.TryParseExact(s, @"hh\:mm", CultureInfo.InvariantCulture, out var t) || TimeSpan.TryParse(s, CultureInfo.InvariantCulture, out t) ? t : TimeSpan.FromHours(fallbackHour);

    internal static string DateText(object v)
    {
        if (v is DateTime d) return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (v is DateOnly o) return o.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var s = Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
        return s.Length > 10 ? s[..10] : s;
    }

    internal static string TimeText(object v)
    {
        if (v is TimeSpan t) return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        if (v is TimeOnly o) return o.ToString("HH:mm", CultureInfo.InvariantCulture);
        if (v is DateTime d) return d.ToString("HH:mm", CultureInfo.InvariantCulture);
        var s = Convert.ToString(v, CultureInfo.InvariantCulture) ?? "08:00";
        return s.Length > 5 ? s[..5] : s;
    }

    // =====================================================================
    // One-time move from the earlier version (App_Data/election-db.json)
    // =====================================================================
    static Db? FromLegacyFile(string legacyDir)
    {
        var file = Path.Combine(legacyDir, "election-db.json");
        if (!File.Exists(file)) return null;
        try
        {
            var db = JsonSerializer.Deserialize<Db>(File.ReadAllText(file));
            if (db == null || db.Version < 2) return null;            // old sample data: start fresh instead
            if (db.Version < Seed.Version) Seed.Upgrade(db);
            Console.WriteLine($"[sql] Copying your existing data from {file} into SQL Server (Voter IDs and codes stay the same).");
            return db;
        }
        catch (Exception e)
        {
            Console.WriteLine($"[sql] Couldn't read {file} ({e.Message}); starting from the class lists.");
            return null;
        }
    }
}

public class SchemaOutdatedException : Exception
{
    public SchemaOutdatedException(string m) : base(m) { }
}
