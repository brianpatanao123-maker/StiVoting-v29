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

    public static (DateTime opens, DateTime closes) Window(Election e)
    {
        var d = DateTime.ParseExact(e.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        return (d + TimeSpan.Parse(e.Opens, CultureInfo.InvariantCulture), d + TimeSpan.Parse(e.Closes, CultureInfo.InvariantCulture));
    }

    /// <summary>Moves the status forward if its time has come. Safe to call often (from requests too).</summary>
    public const string AutoCloseKey = "election.autoClose";

    public void Tick()
    {
        // Only voting that was opened by the schedule closes by itself. Voting opened with the
        // "Open voting" button stays open until an admin closes it.
        var (status, closed) = _store.Read(db => (db.Election.Status,
            db.Election.Status == "Open" && db.Settings.ContainsKey(AutoCloseKey) && Window(db.Election).closes <= DateTime.Now));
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
        if (closed) Close("system");
    }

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
