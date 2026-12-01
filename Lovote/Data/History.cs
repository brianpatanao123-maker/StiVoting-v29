using System.Data.Common;
using System.Globalization;
using System.Text;

namespace StiVoting.Data;

/// <summary>
/// Completed elections (tables ElectionHistory, ElectionHistoryResults, ElectionHistoryPartylists,
/// ElectionHistoryTurnout). An election is copied here when voting closes, and again checked before
/// a reset, so resetting never loses it. History is written once and never changed (the database
/// has triggers that refuse UPDATE/DELETE). Only totals are kept — never who voted for whom.
/// </summary>
public class History
{
    readonly Func<DbConnection> _connect;
    readonly string _s;
    public History(Func<DbConnection> connect, string schema = "dbo") { _connect = connect; _s = schema; }

    public record ResultRow(int PositionSort, string Position, string Type, string? Dept, string Scope, int Eligible,
        string? Candidate, string? Partylist, string? Color, string? Course, int? Year, int Votes, int? Rank, bool Winner);
    public record PartyRow(string Name, string Short, string Color, string Motto, int Candidates, int Won, int Votes);
    public record TurnoutRow(string Dept, string Course, int Year, string Section, int Eligible, int Voted);
    public record Snapshot(Election Election, int Eligible, int Ballots, List<ResultRow> Results, List<PartyRow> Parties, List<TurnoutRow> Turnout);

    /// <summary>Builds the archive copy of the current election. Call inside Store.Read/Write.</summary>
    public static Snapshot Take(Db db)
    {
        var tally = db.Votes.GroupBy(v => (v.PositionId, v.CandidateId)).ToDictionary(x => x.Key, x => x.Count());
        var results = new List<ResultRow>();
        var wonBy = new Dictionary<int, int>();
        foreach (var p in db.Positions.OrderBy(p => p.Order))
        {
            int eligible = db.Voters.Count(v => Rules.IsEligible(p, v));
            var cands = db.Candidates.Where(c => c.PositionId == p.Id)
                .Select(c => (c, votes: tally.GetValueOrDefault((p.Id, c.Id)))).OrderByDescending(x => x.votes).ThenBy(x => x.c.Name).ToList();
            var sorted = cands.Select(x => x.votes).ToList();
            int rank = 0, prev = -1;
            for (int i = 0; i < cands.Count; i++)
            {
                var (c, votes) = cands[i];
                if (votes != prev) { rank = i + 1; prev = votes; }
                var pl = db.Partylists.FirstOrDefault(x => x.Id == c.PartylistId);
                bool winner = Rules.Wins(sorted, i, p.Seats);
                if (winner && pl != null) wonBy[pl.Id] = wonBy.GetValueOrDefault(pl.Id) + 1;
                results.Add(new(p.Order, p.Name, p.Type, p.Dept, Rules.Scope(p), eligible, c.Name, pl?.Name, pl?.Color, c.Course, c.Year, votes, rank, winner));
            }
            results.Add(new(p.Order, p.Name, p.Type, p.Dept, Rules.Scope(p), eligible, null, null, null, null, null, tally.GetValueOrDefault((p.Id, (int?)null)), null, false));
        }
        var parties = db.Partylists.Select(pl => new PartyRow(pl.Name, pl.Short, pl.Color, pl.Motto,
            db.Candidates.Count(c => c.PartylistId == pl.Id), wonBy.GetValueOrDefault(pl.Id),
            db.Votes.Count(v => v.CandidateId != null && db.Candidates.Any(c => c.Id == v.CandidateId && c.PartylistId == pl.Id)))).ToList();
        var turnout = db.Voters.GroupBy(v => (v.Dept, v.Course, v.Year, v.Section))
            .Select(g => new TurnoutRow(g.Key.Dept, g.Key.Course, g.Key.Year, g.Key.Section, g.Count(), g.Count(v => v.HasVoted))).ToList();
        var e = db.Election;
        var copy = new Election { Name = e.Name, SchoolYear = e.SchoolYear, Campus = e.Campus, Date = e.Date, Days = e.Days, Opens = e.Opens, Closes = e.Closes, Status = e.Status, RunId = e.RunId, CreatedAt = e.CreatedAt, ClosedAt = e.ClosedAt };
        return new Snapshot(copy, db.Voters.Count, db.Voters.Count(v => v.HasVoted) + db.RemovedVoted.Count, results, parties, turnout);
    }

    public bool IsArchived(string runId)
    {
        using var conn = _connect();
        conn.Open();
        bool found = false;
        Store.Query(conn, $"SELECT HistoryId FROM {_s}.ElectionHistory WHERE ElectionRunId = @p0", _ => found = true, runId);
        return found;
    }

    /// <summary>Saves the snapshot in one transaction. Does nothing if this election is already archived.</summary>
    public bool Archive(Snapshot s, string by)
    {
        if (IsArchived(s.Election.RunId)) return false;
        using var conn = _connect();
        conn.Open();
        using var tx = conn.BeginTransaction();
        var e = s.Election;
        Store.Exec(conn, tx, $"INSERT INTO {_s}.ElectionHistory (ElectionRunId, ElectionName, SchoolYear, Campus, ElectionDate, VotingOpens, VotingCloses, ClosedAt, ArchivedAt, ArchivedBy, EligibleVoters, BallotsCast) VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p9, @p10, @p11)",
            new object?[] { e.RunId, e.Name, e.SchoolYear, e.Campus, Store.ToDate(e.Date), Store.ToTime(e.Opens, 8), Store.ToTime(e.Closes, 17), e.ClosedAt, DateTime.UtcNow, by.Length > 50 ? by[..50] : by, s.Eligible, s.Ballots });
        int id = 0;
        using (var cmd = conn.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = $"SELECT HistoryId FROM {_s}.ElectionHistory WHERE ElectionRunId = @p0";
            var p = cmd.CreateParameter(); p.ParameterName = "@p0"; p.Value = e.RunId; cmd.Parameters.Add(p);
            id = Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        }
        foreach (var r in s.Results)
            Store.Exec(conn, tx, $"INSERT INTO {_s}.ElectionHistoryResults (HistoryId, PositionSort, PositionName, PositionType, Department, Scope, EligibleVoters, CandidateName, PartylistName, PartylistColor, CourseCode, YearLevel, Votes, RankNo, IsWinner) VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7, @p8, @p9, @p10, @p11, @p12, @p13, @p14)",
                new object?[] { id, r.PositionSort, r.Position, r.Type, r.Dept, r.Scope, r.Eligible, r.Candidate, r.Partylist, r.Color, r.Course, r.Year, r.Votes, r.Rank, r.Winner });
        foreach (var p in s.Parties)
            Store.Exec(conn, tx, $"INSERT INTO {_s}.ElectionHistoryPartylists (HistoryId, PartylistName, ShortName, Color, Motto, CandidateCount, PositionsWon, TotalVotes) VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6, @p7)",
                new object?[] { id, p.Name, p.Short, p.Color, p.Motto, p.Candidates, p.Won, p.Votes });
        foreach (var t in s.Turnout)
            Store.Exec(conn, tx, $"INSERT INTO {_s}.ElectionHistoryTurnout (HistoryId, Department, CourseCode, YearLevel, Section, Eligible, Voted) VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6)",
                new object?[] { id, t.Dept, t.Course, t.Year, t.Section, t.Eligible, t.Voted });
        tx.Commit();
        Console.WriteLine($"[history] Archived \"{e.Name}\" ({e.SchoolYear}) as history #{id}.");
        return true;
    }

    public record Item(int Id, string Name, string SchoolYear, string Campus, string Date, string Opens, string Closes,
        DateTime? ClosedAt, DateTime? ArchivedAt, string? ArchivedBy, int Eligible, int Ballots);

    public List<Item> List()
    {
        var list = new List<Item>();
        using var conn = _connect();
        conn.Open();
        Store.Query(conn, $"SELECT HistoryId, ElectionName, SchoolYear, Campus, ElectionDate, VotingOpens, VotingCloses, ClosedAt, ArchivedAt, ArchivedBy, EligibleVoters, BallotsCast FROM {_s}.ElectionHistory ORDER BY ArchivedAt DESC, HistoryId DESC", r =>
            list.Add(new Item(Store.Int(r, 0), Store.Str(r, 1), Store.Str(r, 2), Store.Str(r, 3), Store.DateText(r.GetValue(4)), Store.TimeText(r.GetValue(5)), Store.TimeText(r.GetValue(6)),
                Store.Utc(r.GetValue(7)), Store.Utc(r.GetValue(8)), Store.StrN(r, 9), Store.Int(r, 10), Store.Int(r, 11))));
        return list;
    }

    public (Dictionary<string, object?> head, List<ResultRow> results, List<PartyRow> parties, List<TurnoutRow> turnout)? Get(int id)
    {
        using var conn = _connect();
        conn.Open();
        Dictionary<string, object?>? head = null;
        Store.Query(conn, $"SELECT ElectionName, SchoolYear, Campus, ElectionDate, VotingOpens, VotingCloses, ClosedAt, ArchivedAt, EligibleVoters, BallotsCast FROM {_s}.ElectionHistory WHERE HistoryId = @p0", r =>
            head = new()
            {
                ["id"] = id, ["name"] = Store.Str(r, 0), ["schoolYear"] = Store.Str(r, 1), ["campus"] = Store.Str(r, 2), ["date"] = Store.DateText(r.GetValue(3)),
                ["opens"] = Store.TimeText(r.GetValue(4)), ["closes"] = Store.TimeText(r.GetValue(5)), ["closedAt"] = Store.Utc(r.GetValue(6)),
                ["archivedAt"] = Store.Utc(r.GetValue(7)), ["eligible"] = Store.Int(r, 8), ["ballots"] = Store.Int(r, 9),
            }, id);
        if (head == null) return null;
        var results = new List<ResultRow>();
        Store.Query(conn, $"SELECT PositionSort, PositionName, PositionType, Department, Scope, EligibleVoters, CandidateName, PartylistName, PartylistColor, CourseCode, YearLevel, Votes, RankNo, IsWinner FROM {_s}.ElectionHistoryResults WHERE HistoryId = @p0 ORDER BY PositionSort, CASE WHEN CandidateName IS NULL THEN 1 ELSE 0 END, Votes DESC", r =>
            results.Add(new(Store.Int(r, 0), Store.Str(r, 1), Store.Str(r, 2), Store.StrN(r, 3), Store.Str(r, 4), Store.Int(r, 5), Store.StrN(r, 6), Store.StrN(r, 7), Store.StrN(r, 8)?.Trim(),
                Store.StrN(r, 9), Store.IntN(r, 10), Store.Int(r, 11), Store.IntN(r, 12), Convert.ToBoolean(r.GetValue(13), CultureInfo.InvariantCulture))), id);
        var parties = new List<PartyRow>();
        Store.Query(conn, $"SELECT PartylistName, ShortName, Color, Motto, CandidateCount, PositionsWon, TotalVotes FROM {_s}.ElectionHistoryPartylists WHERE HistoryId = @p0 ORDER BY PositionsWon DESC, TotalVotes DESC", r =>
            parties.Add(new(Store.Str(r, 0), Store.Str(r, 1), Store.Str(r, 2).Trim(), Store.Str(r, 3), Store.Int(r, 4), Store.Int(r, 5), Store.Int(r, 6))), id);
        var turnout = new List<TurnoutRow>();
        Store.Query(conn, $"SELECT Department, CourseCode, YearLevel, Section, Eligible, Voted FROM {_s}.ElectionHistoryTurnout WHERE HistoryId = @p0 ORDER BY Department, CourseCode, YearLevel, Section", r =>
            turnout.Add(new(Store.Str(r, 0), Store.Str(r, 1), Store.Int(r, 2), Store.Str(r, 3), Store.Int(r, 4), Store.Int(r, 5))), id);
        return (head, results, parties, turnout);
    }

    /// <summary>Results CSV with the same columns as the live results export.</summary>
    public static string ResultsCsv(string title, IEnumerable<ResultRow> rows)
    {
        var sb = new StringBuilder(Csv(title) + "\r\n");
        sb.Append("Department,Position,For,Rank,Candidate,Program,Party-list,Votes,Share of ballots,Winner\r\n");
        foreach (var pos in rows.GroupBy(r => (r.PositionSort, r.Position)))
        {
            int total = pos.Sum(r => r.Votes);
            foreach (var r in pos)
            {
                var share = total == 0 ? "0.0%" : (r.Votes * 100.0 / total).ToString("0.0", CultureInfo.InvariantCulture) + "%";
                var prog = r.Course == null ? "" : $"{r.Course} {(r.Year is int y ? Rules.YearLabel(y) : "")}".Trim();
                sb.Append(string.Join(",", Csv(r.Dept ?? "All"), Csv(r.Position), Csv(r.Scope), r.Rank?.ToString(CultureInfo.InvariantCulture) ?? "",
                    Csv(r.Candidate ?? "Abstain"), Csv(prog), Csv(r.Candidate == null ? "" : r.Partylist ?? "Independent"), r.Votes, share, r.Winner ? "Yes" : "")).Append("\r\n");
            }
        }
        return sb.ToString();
    }

    /// <summary>Quotes a CSV cell when needed, and stops spreadsheet formulas (=, +, -, @) from running.</summary>
    public static string Csv(string s)
    {
        if (s.Length > 0 && "=+-@\t\r".Contains(s[0])) s = "'" + s;
        return s.Contains(',') || s.Contains('"') || s.Contains('\n') ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
    }
}
