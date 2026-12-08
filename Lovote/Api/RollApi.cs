using StiVoting.Data;

namespace StiVoting.Api;

public record RuleReq(VoterRule? Rule);
public record SendLinksReq(string[]? StudentNos);

/// <summary>
/// Who can vote in the election open in the admin (its conditions, picked from the campus list),
/// and e-mailing each of them their personal voting link and QR code.
/// </summary>
public static class RollApi
{
    public static void MapRollApi(this WebApplication app)
    {
        var g = app.MapGroup("/api/admin").RequireAuthorization("admin");

        // Choices for the conditions: programs, levels and sections found on the campus list.
        g.MapGet("/election/voters", (Organization o, Council c) =>
        {
            var (rule, status, count, voted, sent) = o.Store.Read(db => (Roll.RuleOf(db, o.Id == 0), db.Election.Status, db.Voters.Count, db.Voters.Count(v => v.HasVoted), db.Voters.Count(v => v.LinkSentAt != null)));
            return c.Read(db =>
            {
                var picks = rule.Include.Concat(rule.Exclude).ToHashSet();
                return new
                {
                    rule, count, voted, sent, locked = status is "Open" or "Scheduled", status,
                    picked = db.Students.Where(s => picks.Contains(s.StudentNo)).Select(Brief).ToList(),
                    options = Options(db),
                };
            });
        });

        g.MapPost("/election/voters/preview", (RuleReq r, Council c) =>
        {
            var rule = (r.Rule ?? VoterRule.All).Clean();
            return c.Read(db =>
            {
                var hit = db.Students.Where(rule.Matches).ToList();
                return new { count = hit.Count, sample = hit.OrderBy(s => s.Name).Take(6).Select(s => s.Name).ToList() };
            });
        });

        g.MapPut("/election/voters", (RuleReq r, Organization o, Elections all) =>
        {
            var rule = (r.Rule ?? VoterRule.All).Clean();
            o.Store.Write(db =>
            {
                if (db.Election.Status is "Open" or "Scheduled") throw new ApiError(423, "Voting is open or scheduled, so who can vote is locked. Go back to draft to change it.");
                Roll.SetRule(db, rule);
                return 0;
            });
            return new { count = all.Sync(o) };
        });

        // Campus students for hand-picking (by name, Voter ID, LRN or e-mail).
        g.MapGet("/students", (Council c, string? q) => c.Read(db =>
        {
            var t = (q ?? "").Trim();
            if (t.Length < 2) return new List<object>();
            return db.Students.Where(s => s.StudentNo.Contains(t) || s.Name.Contains(t, StringComparison.OrdinalIgnoreCase) || (s.Email ?? "").Contains(t, StringComparison.OrdinalIgnoreCase))
                .OrderBy(s => s.Name).Take(25).Select(Brief).ToList();
        }));

        // This election's voters with their e-mail and link status (for Resend).
        g.MapGet("/election/roll", (Organization o, Council c, string? q, string? show, int? page) =>
        {
            var emails = c.Read(db => db.Students.ToDictionary(s => s.StudentNo, s => s.Email));
            return o.Store.Read(db =>
            {
                IEnumerable<Voter> vs = db.Voters;
                var t = (q ?? "").Trim();
                if (t.Length > 0) vs = vs.Where(v => v.StudentNo.Contains(t) || v.Name.Contains(t, StringComparison.OrdinalIgnoreCase) || (emails.GetValueOrDefault(v.StudentNo) ?? "").Contains(t, StringComparison.OrdinalIgnoreCase));
                vs = show switch
                {
                    "unsent" => vs.Where(v => v.LinkSentAt == null && !v.HasVoted),
                    "sent" => vs.Where(v => v.LinkSentAt != null),
                    "voted" => vs.Where(v => v.HasVoted),
                    "no-email" => vs.Where(v => string.IsNullOrEmpty(emails.GetValueOrDefault(v.StudentNo))),
                    _ => vs,
                };
                var list = vs.OrderBy(v => v.Name).ToList();
                int pg = Math.Max(1, page ?? 1);
                return new
                {
                    total = list.Count, page = pg, size = 50,
                    counts = new { all = db.Voters.Count, sent = db.Voters.Count(v => v.LinkSentAt != null), unsent = db.Voters.Count(v => v.LinkSentAt == null && !v.HasVoted), voted = db.Voters.Count(v => v.HasVoted), noEmail = db.Voters.Count(v => string.IsNullOrEmpty(emails.GetValueOrDefault(v.StudentNo))) },
                    items = list.Skip((pg - 1) * 50).Take(50).Select(v => new { v.StudentNo, v.Name, v.Course, v.Year, v.Section, email = emails.GetValueOrDefault(v.StudentNo), v.LinkSentAt, v.HasVoted }),
                };
            });
        });

        // Send: everyone not yet sent (no list), or Resend to the chosen students.
        g.MapPost("/election/links", (SendLinksReq r, Organization o, LinkSender sender, HttpContext ctx) =>
        {
            var net = SettingsApi.VoterNetworks();
            if (net.Count == 0) throw new ApiError(400, "This laptop isn't connected to a network, so there's no link to send. Connect it to the school Wi-Fi or router first.");
            var only = r.StudentNos?.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
            if (only is { Count: 0 }) throw new ApiError(400, "Choose at least one student.");
            return sender.Start(o, only, $"http://{net[0].Ip}:{ctx.Connection.LocalPort}/");
        });
        g.MapGet("/election/links", (Organization o, LinkSender sender) => sender.Progress(o.Id) ?? new LinkSender.Job(0, 0, 0, false, null, new(), false));
    }

    static object Brief(Voter s) => new { s.StudentNo, s.Name, s.Course, s.Year, s.Section, s.Dept };

    static object Options(Db db) => new
    {
        depts = Rules.Depts,
        courses = db.Courses.Select(c => new { c.Code, c.Name, c.Dept, c.Years }),
        years = db.Courses.SelectMany(c => c.Years.Select(y => new { year = y, label = Rules.YearLabel(y), dept = c.Dept })).DistinctBy(x => x.year).OrderBy(x => x.year),
        sections = db.Students.Select(s => s.Section).Distinct().OrderBy(s => s.Length).ThenBy(s => s),
    };
}
