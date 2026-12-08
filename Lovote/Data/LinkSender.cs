using System.Collections.Concurrent;
using System.Globalization;

namespace StiVoting.Data;

/// <summary>
/// E-mails each voter their personal voting link and QR code, one by one in the background, so a few
/// thousand e-mails don't hold up the admin page. One run per election at a time; the page polls Progress.
/// </summary>
public class LinkSender
{
    public record Job(int Total, int Sent, int Failed, bool Running, string? Stopped, List<string> Problems, bool TestMode);

    readonly Elections _all;
    readonly Mailer _mail;
    readonly CodeVault _vault;
    readonly ConcurrentDictionary<int, Job> _jobs = new();
    public LinkSender(Elections all, Mailer mail, CodeVault vault) { _all = all; _mail = mail; _vault = vault; }

    public Job? Progress(int electionId) => _jobs.TryGetValue(electionId, out var j) ? j : null;

    /// <summary>Starts sending. Without a list: everyone in this election who hasn't voted and hasn't been sent a link yet.</summary>
    public Job Start(Organization o, IReadOnlyCollection<string>? only, string baseUrl)
    {
        if (_jobs.TryGetValue(o.Id, out var running) && running.Running) throw new ApiError(409, "Links are already being sent for this election.");
        var (election, targets) = o.Store.Read(db => (db.Election,
            db.Voters.Where(v => !v.HasVoted && (only == null ? v.LinkSentAt == null : only.Contains(v.StudentNo))).Select(v => v.StudentNo).ToList()));
        if (election.Status == "Closed") throw new ApiError(400, "Voting for this election has closed.");
        if (targets.Count == 0) throw new ApiError(400, only == null ? "Everyone who can still vote has already been sent a link. Use Resend to send again." : "Choose at least one student who hasn't voted yet.");
        var job = new Job(targets.Count, 0, 0, true, null, new(), !_mail.Configured);
        _jobs[o.Id] = job;
        _ = Task.Run(() => Run(o, election, targets, baseUrl));
        return job;
    }

    async Task Run(Organization o, Election e, List<string> targets, string baseUrl)
    {
        var campus = _all.Council.Read(db => db.Students.ToDictionary(s => s.StudentNo, s => (s.Name, s.Email, s.CodeEnc)));
        var when = string.Join(", ", (e.Days.Count > 0 ? e.Days : new() { e.Date }).Select(d => DateTime.ParseExact(d, "yyyy-MM-dd", CultureInfo.InvariantCulture).ToString("MMMM d, yyyy", CultureInfo.GetCultureInfo("en-US"))));
        var hours = $"{DateTime.Today.Add(TimeSpan.Parse(e.Opens, CultureInfo.InvariantCulture)):h:mm tt} to {DateTime.Today.Add(TimeSpan.Parse(e.Closes, CultureInfo.InvariantCulture)):h:mm tt}";
        int inARow = 0;
        foreach (var sn in targets)
        {
            string? problem = null;
            if (!campus.TryGetValue(sn, out var s)) problem = "not on the campus list";
            else if (string.IsNullOrWhiteSpace(s.Email)) problem = "no e-mail";
            var code = problem == null ? _vault.Reveal(s.CodeEnc) : null;
            if (problem == null && code == null) problem = "no voting code";
            if (problem == null)
            {
                // The ID and code ride after '#', so they stay on the student's device and never reach the server's records.
                var link = $"{baseUrl}{(o.Id != 0 ? "?e=" + o.Id : "")}#id={sn}&code={Uri.EscapeDataString(code!)}";
                var first = s.Name.Contains(',') ? s.Name[(s.Name.IndexOf(',') + 1)..].Trim().Split(' ')[0] : s.Name.Split(' ')[0];
                first = first.Length > 0 ? char.ToUpper(first[0]) + first[1..].ToLowerInvariant() : "there";
                try
                {
                    await _mail.Send(s.Email!, $"Your voting link: {e.Name}", $"Hi {first}, it's time to vote",
                        $"You can vote in {e.Name} on {when}, {hours}. Tap the button to open your ballot: your Voter ID ({sn}) and voting code are filled in for you. Your voting code is {code}.",
                        link: (link, "Vote now", "This link is only for you. Don't forward it: anyone who opens it can vote in your place. It works on the school network (campus Wi-Fi or computers)."),
                        qr: Qr(link), fallback: "If the button doesn't work, open this link on a phone or computer connected to the school network:");
                    o.Store.Write(db => { var v = db.Voters.FirstOrDefault(x => x.StudentNo == sn); if (v != null) v.LinkSentAt = DateTime.UtcNow; return 0; });
                    inARow = 0;
                    Update(o.Id, j => j with { Sent = j.Sent + 1 });
                }
                catch (Exception ex) { problem = _mail.LastError ?? ex.Message; inARow++; }
            }
            if (problem != null)
            {
                Update(o.Id, j => j with { Failed = j.Failed + 1, Problems = j.Problems.Count < 200 ? j.Problems.Append($"{sn} {s.Name}: {problem}").ToList() : j.Problems });
                // Five failures in a row usually means the mail server refused (daily limit, wrong password, no internet).
                if (inARow >= 5) { Update(o.Id, j => j with { Running = false, Stopped = $"Stopped after 5 failures in a row: {problem}" }); return; }
            }
            await Task.Delay(_mail.Configured ? 400 : 0);   // gentle on the mail server
        }
        Update(o.Id, j => j with { Running = false });
    }

    void Update(int id, Func<Job, Job> f) => _jobs.AddOrUpdate(id, _ => throw new InvalidOperationException(), (_, j) => f(j));

    public static byte[] Qr(string text)
    {
        using var gen = new QRCoder.QRCodeGenerator();
        using var data = gen.CreateQrCode(text, QRCoder.QRCodeGenerator.ECCLevel.M);
        return new QRCoder.PngByteQRCode(data).GetGraphic(8);
    }
}
