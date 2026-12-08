using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using StiVoting.Data;

namespace StiVoting.Api;

public record ColorsReq(string? Primary, string? Accent, string? Highlight, string? Sidebar);
public record SiteTextReq(string? Tagline);
public record BallotViewReq(string? View);
public record LoaderReq(bool? Enabled, string? When, string? Background, string? Logo, string? Bar, string? Motion, string? Size, string? Message, int? MinMs, string? LogoColor, string? BarColor);
public record PresentReq(int? PerSlide, int? Seconds, string? Dept, string? Theme, string? Accent, string? Background, string? Transition,
    bool? ShowPhotos, bool? ShowParty, bool? ShowTurnout, string? Title);

/// <summary>Settings: system colors, front-page banner, presentation options and share link, election history.</summary>
public static class SettingsApi
{
    public const string ColorsKey = "theme.colors", BannerKey = "site.banner", TaglineKey = "site.tagline",
        PresentKey = "presentation.options", PresentTokenKey = "presentation.tokenHash", LoaderKey = "site.loader",
        BallotViewKey = "site.ballotView";

    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public record Colors(string Primary, string Accent, string Highlight, string? Sidebar = null);   // no sidebar color: it follows light and dark mode
    public record PresentOptions(int PerSlide, int Seconds, string Dept, string Theme, string Accent, string Background, string Transition,
        bool ShowPhotos, bool ShowParty, bool ShowTurnout, string Title);

    public static readonly Colors DefaultColors = new("#0072BC", "#FFF200", "#FCAF17");
    public static readonly PresentOptions DefaultPresent = new(2, 12, "all", "light", "#FCAF17", "#0072BC", "up", true, true, true, "");
    /// <summary>Loading screen look (Settings → Appearance).</summary>
    public record LoaderOptions(bool Enabled, string When, string Background, string Logo, string Bar, string Motion, string Size, string Message, int MinMs, string? LogoColor = null, string? BarColor = null);
    public static readonly LoaderOptions DefaultLoader = new(true, "first", "match", "primary", "sti", "fill", "md", "", 900, "#0072BC", "#FCAF17");
    static string Pick(string? v, string fallback, params string[] allowed) => v != null && allowed.Contains(v) ? v : fallback;

    public const string DefaultTagline = "Different ambitions. One community. Make your voice count.";

    public static T Get<T>(Db db, string key, T fallback)
    {
        if (!db.Settings.TryGetValue(key, out var v)) return fallback;
        try { return JsonSerializer.Deserialize<T>(v, Json) ?? fallback; } catch { return fallback; }
    }

    public static void MapSettingsApi(this WebApplication app)
    {
        // Used by every page: colors, banner and tagline (no sign-in needed).
        app.MapGet("/api/public/site", (Store s, Council council) => { var voterIdleMinutes = council.Read(db => Get(db, AppConfig.SecurityKey, AppConfig.DefaultSecurity).VoterIdleMinutes); return s.Read(db => new
        {
            colors = Get(db, ColorsKey, DefaultColors),
            banner = db.Settings.GetValueOrDefault(BannerKey) ?? "/img/banner.jpg",
            tagline = db.Settings.GetValueOrDefault(TaglineKey) ?? DefaultTagline,
            ballotView = db.Settings.GetValueOrDefault(BallotViewKey) ?? "scroll",   // "scroll" (all positions) or "paged" (Previous / Next)
            voterIdleMinutes,
            loader = Get(db, LoaderKey, DefaultLoader),
        }); });

        // Presentation data: for a signed-in admin, or anyone with the presentation link.
        app.MapGet("/api/present/data", (string? k, Store s, Schedule sched, HttpContext ctx) =>
        {
            var isAdmin = string.IsNullOrEmpty(k) && ctx.User.IsInRole("admin");   // with a link, the link decides (it may be another election's)
            if (!isAdmin)
            {
                var ok = s.Read(db => db.Settings.TryGetValue(PresentTokenKey, out var h) && !string.IsNullOrEmpty(k) && k.Length <= 100 &&
                    CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Sha(k)), Encoding.ASCII.GetBytes(h)));
                if (!ok) throw new ApiError(403, "This presentation link isn't valid anymore. Ask the election admin for the new link.");
            }
            sched.Tick();
            return s.Read(db =>
            {
                var tally = db.Votes.GroupBy(v => (v.PositionId, v.CandidateId)).ToDictionary(x => x.Key, x => x.Count());
                var results = db.Positions.OrderBy(p => p.Order).Select(p =>
                {
                    var cands = db.Candidates.Where(c => c.PositionId == p.Id)
                        .Select(c => new { c.Id, c.Name, c.PartylistId, c.Photo, votes = tally.GetValueOrDefault((p.Id, c.Id)) })
                        .OrderByDescending(c => c.votes).ToList();
                    int abstain = tally.GetValueOrDefault((p.Id, (int?)null));
                    var votes = cands.Select(c => c.votes).ToList();
                    return new
                    {
                        p.Id, p.Name, p.Dept, p.Seats, scope = Rules.Scope(p), eligible = db.Voters.Count(v => Rules.IsEligible(p, v)),
                        total = p.Seats == 1 ? cands.Sum(c => c.votes) + abstain : db.Voters.Count(v => v.HasVoted && Rules.IsEligible(p, v)),
                        abstain, candidates = cands,
                        winners = cands.Where((c, i) => Rules.Wins(votes, i, p.Seats)).Select(c => c.Id).ToList()
                    };
                }).ToList();
                return new
                {
                    options = Get(db, PresentKey, DefaultPresent),
                    election = new { db.Election.Name, db.Election.SchoolYear, db.Election.Campus, db.Election.Status },
                    eligible = db.Voters.Count, voted = db.Voters.Count(v => v.HasVoted),
                    results,
                    partylists = db.Partylists.Select(pl => new { pl.Id, pl.Name, pl.Short, pl.Color, pl.Logo }),
                    isAdmin,
                };
            });
        });

        var g = app.MapGroup("/api/admin/settings").RequireAuthorization("admin");

        g.MapGet("/", (Store s, HttpContext ctx) => s.Read(db => new
        {
            colors = Get(db, ColorsKey, DefaultColors),
            defaults = DefaultColors,
            banner = db.Settings.GetValueOrDefault(BannerKey),
            tagline = db.Settings.GetValueOrDefault(TaglineKey) ?? DefaultTagline,
            ballotView = db.Settings.GetValueOrDefault(BallotViewKey) ?? "scroll",   // "scroll" (all positions) or "paged" (Previous / Next)
            presentation = Get(db, PresentKey, DefaultPresent),
            presentationLinkActive = db.Settings.ContainsKey(PresentTokenKey),
            loader = Get(db, LoaderKey, DefaultLoader),
            loaderDefaults = DefaultLoader,
        }));

        g.MapPut("/loader", (LoaderReq r, Store s) =>
        {
            var d = DefaultLoader;
            var o = new LoaderOptions(
                r.Enabled ?? true,
                Pick(r.When, d.When, "first", "always"),
                Pick(r.Background, d.Background, "match", "light", "dark", "brand"),
                Pick(r.Logo, d.Logo, "primary", "ink", "white", "accent", "highlight", "custom"),
                Pick(r.Bar, d.Bar, "sti", "accent", "highlight", "primary", "custom"),
                Pick(r.Motion, d.Motion, "fill", "sweep", "pulse"),
                Pick(r.Size, d.Size, "sm", "md", "lg"),
                Check.Text(r.Message, "Message", 60, required: false),
                Math.Clamp(r.MinMs ?? d.MinMs, 0, 3000),
                string.IsNullOrWhiteSpace(r.LogoColor) ? d.LogoColor : Check.Hex(r.LogoColor, "Logo color"),
                string.IsNullOrWhiteSpace(r.BarColor) ? d.BarColor : Check.Hex(r.BarColor, "Line color"));
            return s.Write(db => { db.Settings[LoaderKey] = JsonSerializer.Serialize(o, Json); return o; });
        });
        g.MapDelete("/loader", (Store s) => s.Write(db => { db.Settings.Remove(LoaderKey); return DefaultLoader; }));

        g.MapPut("/colors", (ColorsReq r, Store s) =>
        {
            var c = new Colors(Check.Hex(r.Primary, "Main color"), Check.Hex(r.Accent, "Accent color"), Check.Hex(r.Highlight, "Highlight color"),
                string.IsNullOrWhiteSpace(r.Sidebar) ? null : Check.Hex(r.Sidebar, "Sidebar color"));
            return s.Write(db => { db.Settings[ColorsKey] = JsonSerializer.Serialize(c, Json); return c; });
        });
        g.MapDelete("/colors", (Store s) => s.Write(db => { db.Settings.Remove(ColorsKey); return DefaultColors; }));

        g.MapPut("/ballot-view", (BallotViewReq r, Store s) =>
        {
            var v = Pick(r.View, "scroll", "scroll", "paged");
            return s.Write(db => { if (v == "scroll") db.Settings.Remove(BallotViewKey); else db.Settings[BallotViewKey] = v; return new { ballotView = v }; });
        });

        g.MapPut("/tagline", (SiteTextReq r, Store s) =>
        {
            var t = Check.Text(r.Tagline, "Tagline", 140, required: false);
            return s.Write(db => { if (t.Length == 0) db.Settings.Remove(TaglineKey); else db.Settings[TaglineKey] = t; return new { ok = true }; });
        });

        g.MapPost("/banner", async (HttpRequest req, Store s, IWebHostEnvironment env) =>
        {
            var form = await req.ReadFormAsync();
            var url = await Uploads.SaveImage(form.Files.FirstOrDefault(), env.WebRootPath, "banner", 8);
            var old = s.Write(db => { var o = db.Settings.GetValueOrDefault(BannerKey); db.Settings[BannerKey] = url; return o; });
            Uploads.Delete(old, env.WebRootPath);
            return Results.Ok(new { banner = url });
        });
        g.MapDelete("/banner", (Store s, IWebHostEnvironment env) =>
        {
            var old = s.Write(db => { var o = db.Settings.GetValueOrDefault(BannerKey); db.Settings.Remove(BannerKey); return o; });
            Uploads.Delete(old, env.WebRootPath);
            return Results.Ok(new { banner = "/img/banner.jpg" });
        });

        g.MapPut("/presentation", (PresentReq r, Store s) =>
        {
            var o = new PresentOptions(
                r.PerSlide is 1 or 2 or 4 ? r.PerSlide.Value : 2,
                Math.Clamp(r.Seconds ?? 12, 5, 120),
                r.Dept is "College" or "Basic Education" ? r.Dept : "all",
                r.Theme is "dark" or "brand" ? r.Theme : "light",
                Check.Hex(r.Accent ?? DefaultPresent.Accent, "Accent color"),
                Check.Hex(r.Background ?? DefaultPresent.Background, "Brand background"),
                r.Transition is "fade" or "zoom" or "none" ? r.Transition : "up",
                r.ShowPhotos ?? true, r.ShowParty ?? true, r.ShowTurnout ?? true,
                Check.Text(r.Title, "Title", 80, required: false));
            return s.Write(db => { db.Settings[PresentKey] = JsonSerializer.Serialize(o, Json); return o; });
        });

        // Presentation link: a secret key in the address. Only its hash is stored; making a new link turns the old one off.
        g.MapPost("/presentation/link", (Store s, Organization org, HttpContext ctx) =>
        {
            var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
            s.Write(db => { db.Settings[PresentTokenKey] = Sha(key); return 0; });
            var port = ctx.Connection.LocalPort;
            var urls = LanAddresses().Select(ip => $"http://{ip}:{port}/present.html?k={key}&e={org.Id}").ToList();
            urls.Add($"http://localhost:{port}/present.html?k={key}&e={org.Id}");
            return Results.Ok(new { urls });
        });
        g.MapDelete("/presentation/link", (Store s) => s.Write(db => { db.Settings.Remove(PresentTokenKey); return new { ok = true }; }));

        // ---------------- Election history ----------------
        var h = app.MapGroup("/api/admin/history").RequireAuthorization("admin");
        h.MapGet("/", (History hist) => hist.List());
        h.MapGet("/{id:int}", (int id, History hist) =>
        {
            var x = hist.Get(id) ?? throw new ApiError(404, "That election isn't in the history.");
            return new { x.head, x.results, x.parties, x.turnout };
        });
        h.MapGet("/{id:int}/results.csv", (int id, History hist) =>
        {
            var x = hist.Get(id) ?? throw new ApiError(404, "That election isn't in the history.");
            var title = $"{x.head["name"]} - {x.head["schoolYear"]} - final results ({x.head["ballots"]} of {x.head["eligible"]} voted)";
            var csv = History.ResultsCsv(title, x.results);
            var file = $"results-{Safe(x.head["schoolYear"]?.ToString())}-{id}.csv";
            return Results.File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray(), "text/csv", file);
        });
    }

    static string Sha(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
    static string Safe(string? s) => new string((s ?? "election").Where(char.IsLetterOrDigit).ToArray());

    /// <summary>
    /// This laptop's addresses for voters, best first: a cable or Wi-Fi network with a router, then other
    /// networks, then the Mobile hotspot (always 192.168.137.1), then virtual adapters (VPN, Hyper-V…) last.
    /// The first one is the main voter link and its QR code; it is worked out again at every request.
    /// </summary>
    public static List<(IPAddress Ip, string Network)> VoterNetworks() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(n =>
            {
                var p = n.GetIPProperties();
                bool router = p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));
                bool wired = n.NetworkInterfaceType == NetworkInterfaceType.Ethernet, wifi = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
                bool virt = System.Text.RegularExpressions.Regex.IsMatch(n.Name + " " + n.Description, "Virtual|Hyper-V|VMware|VirtualBox|vEthernet|WSL|Docker|Bluetooth|TAP-|VPN|Tailscale|ZeroTier", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                return p.UnicastAddresses.Select(a => a.Address)
                    .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a) && !a.ToString().StartsWith("169.254."))
                    .Select(a =>
                    {
                        bool hotspot = a.ToString().StartsWith("192.168.137.");   // Windows always gives its Mobile hotspot this network
                        int rank = hotspot ? 6 : virt ? 9 : (router ? 0 : 3) + (wired ? 0 : wifi ? 1 : 2);
                        return (a, hotspot ? "Mobile hotspot" : wired && !virt ? "Cable (Ethernet)" : wifi ? "Wi-Fi" : n.Name, rank);
                    });
            })
            .OrderBy(x => x.rank).Select(x => (x.a, x.Item2)).ToList();

    public static IEnumerable<IPAddress> LanAddresses() => VoterNetworks().Select(x => x.Ip);
}
