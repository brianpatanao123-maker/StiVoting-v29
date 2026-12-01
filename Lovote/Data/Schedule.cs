using System.Globalization;

namespace StiVoting.Data;

/// <summary>
/// Opens and closes voting by itself. A Scheduled election opens at the set date + opening time
/// and closes at the closing time (times are this laptop's local time). When voting closes,
/// the results are copied to the election history.
/// </summary>
public class Schedule
{
    readonly Store _store;
    readonly History _history;
    public Schedule(Store store, History history) { _store = store; _history = history; }

    public const string DaysKey = "election.days";

    /// <summary>Sets the election days (sorted, at least one). More than one is kept in AppSettings, so the tables stay the same.</summary>
    public static void SetDays(Db db, List<string> days)
    {
        db.Election.Date = days[0];
        db.Election.Days = days;
        if (days.Count > 1) db.Settings[DaysKey] = string.Join(",", days); else db.Settings.Remove(DaysKey);
    }

    /// <summary>The voting hours of today or the next election day; of the last day once all have passed.</summary>
    public static (DateTime opens, DateTime closes) Window(Election e) => Window(e, DateTime.Now);
    public static (DateTime opens, DateTime closes) Window(Election e, DateTime now)
    {
        (DateTime opens, DateTime closes) w = default;
        foreach (var day in e.Days.Count > 0 ? e.Days : new List<string> { e.Date })
        {
            var d = DateTime.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            w = (d + TimeSpan.Parse(e.Opens, CultureInfo.InvariantCulture), d + TimeSpan.Parse(e.Closes, CultureInfo.InvariantCulture));
            if (w.closes > now) break;
        }
        return w;
    }

    /// <summary>Moves the status forward if its time has come. Safe to call often (from requests too).</summary>
    public const string AutoCloseKey = "election.autoClose";

    public void Tick()
    {
        // Only voting that was opened by the schedule closes by itself. Voting opened with the
        // "Open voting" button stays open until an admin closes it.
        var status = _store.Read(db => db.Election.Status);
        var over = status == "Open" && _store.Read(db => db.Settings.ContainsKey(AutoCloseKey) && Ended(db));
        if (status == "Scheduled" && _store.Read(db => Window(db.Election).opens <= DateTime.Now))
        {
            _store.Write(db =>
            {
                if (db.Election.Status != "Scheduled") return 0;
                var w = Window(db.Election);
                if (w.closes <= DateTime.Now) { db.Election.Status = "Closed"; db.Election.ClosedAt = DateTime.UtcNow; }
                else { db.Election.Status = "Open"; db.Settings[AutoCloseKey] = "1"; }
                Console.WriteLine($"[schedule] Voting is now {db.Election.Status.ToLowerInvariant()} ({DateTime.Now:HH:mm}).");
                return 0;
            });
        }
        if (!over) return;
        // Between two election days voting waits as Scheduled, so the results aren't final yet. After the last day it closes.
        var last = _store.Write(db =>
        {
            if (db.Election.Status != "Open" || !Ended(db)) return false;
            if (Window(db.Election).closes <= DateTime.Now) return true;
            db.Election.Status = "Scheduled";
            db.Settings.Remove(AutoCloseKey);
            Console.WriteLine($"[schedule] Voting is done for today and opens again on {Window(db.Election).opens:MMMM d 'at' HH:mm}.");
            return false;
        });
        if (last) Close("system");
    }

    static bool Ended(Db db) { var (opens, closes) = Window(db.Election); return closes <= DateTime.Now || opens > DateTime.Now; }

    /// <summary>Opens voting now (also used to reopen a closed election).</summary>
    public void Open(string by)
    {
        _store.Write(db =>
        {
            db.Election.Status = "Open";
            db.Election.ClosedAt = null;
            db.Settings.Remove(AutoCloseKey);
            Console.WriteLine($"[voting] Voting opened by {by} at {DateTime.Now:HH:mm}.");
            return 0;
        });
    }

    /// <summary>Closes voting. It can be reopened; the results go to the history when the election is reset.</summary>
    public void Close(string by)
    {
        _store.Write(db =>
        {
            if (db.Election.Status != "Open") return 0;
            db.Election.Status = "Closed";
            db.Election.ClosedAt = DateTime.UtcNow;
            db.Settings.Remove(AutoCloseKey);
            Console.WriteLine($"[voting] Voting closed by {by} at {DateTime.Now:HH:mm}.");
            return 0;
        });
    }

    string? _archivedRun;

    /// <summary>Copies a closed election to the history once. Returns false if it couldn't be saved.</summary>
    public bool ArchiveIfNeeded(string by, bool evenIfNotClosed = false)
    {
        var runId = _store.Read(db => db.Election.RunId);
        if (_archivedRun == runId) return true;
        try
        {
            if (_history.IsArchived(runId)) { _archivedRun = runId; return true; }
            var snap = _store.Read(db => db.Election.Status == "Closed" || evenIfNotClosed ? History.Take(db) : null);
            if (snap == null) return true;
            _history.Archive(snap, by);
            _archivedRun = runId;
            return true;
        }
        catch (Exception ex) { Console.WriteLine($"[history] Couldn't archive yet: {ex.Message}"); return false; }
    }
}
