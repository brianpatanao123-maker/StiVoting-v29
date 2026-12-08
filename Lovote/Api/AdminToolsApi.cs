using System.Security.Claims;
using StiVoting.Data;

namespace StiVoting.Api;

public record EmailSettingsReq(string? Host, int? Port, bool? Ssl, string? User, string? Password, string? From, string? FromName, bool? ClearPassword);
public record TestEmailReq(string? To);
public record SecurityReq(int? LockoutAttempts, int? LockoutMinutes, int? AdminIdleMinutes, int? VoterIdleMinutes);
public record OAuthReq(string? ClientId, string? ClientSecret, string? Tenant, bool? Remove);

public static class AppInfo
{
    public const string Name = "LoVote — STI Student Elections";
    public const string Version = "29";
    public const string Released = "November 2026";
}

/// <summary>Admin tools: global search, dropdown data, e-mail settings, security settings, Google / Microsoft sign-in setup.</summary>
public static class AdminToolsApi
{
    public static void MapAdminToolsApi(this WebApplication app)
    {
        var g = app.MapGroup("/api/admin").RequireAuthorization("admin");

        // ---------------- About (Settings → About) ----------------
        g.MapGet("/about", (Store s, Council council, IConfiguration conf, IWebHostEnvironment env, History hist) =>
        {
            string? server = null, database = null;
            try
            {
                var b = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = conf.GetConnectionString("StiVotingDb") ?? "" };
                foreach (var k in new[] { "Server", "Data Source", "Address" }) if (b.TryGetValue(k, out var v)) { server = v?.ToString(); break; }
                foreach (var k in new[] { "Database", "Initial Catalog" }) if (b.TryGetValue(k, out var v)) { database = v?.ToString(); break; }
            }
            catch { }
            var started = System.Diagnostics.Process.GetCurrentProcess().StartTime;
            var admins = council.Read(db => db.Admins.Count(a => a.Status == "Active"));
            return s.Read(db => new
            {
                version = AppInfo.Version, released = AppInfo.Released,
                runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
                os = System.Runtime.InteropServices.RuntimeInformation.OSDescription,
                machine = Environment.MachineName,
                server, database = database is { Length: > 0 } ? System.IO.Path.GetFileName(database) : null,
                startedAt = started.ToUniversalTime(),
                counts = new { voters = db.Voters.Count, positions = db.Positions.Count, candidates = db.Candidates.Count, admins, pastElections = hist.List().Count() },
            });
        });

        // ---------------- Search (voters, candidates, positions, party-lists, programs, past elections) ----------------
        g.MapGet("/search", (string? q, Store s, History hist) =>
        {
            var t = (q ?? "").Trim();
            if (t.Length < 2) return Results.Ok(new { voters = Array.Empty<object>(), candidates = Array.Empty<object>(), positions = Array.Empty<object>(), partylists = Array.Empty<object>(), programs = Array.Empty<object>(), history = Array.Empty<object>() });
            if (t.Length > 80) t = t[..80];
            bool Has(string? v) => v != null && v.Contains(t, StringComparison.OrdinalIgnoreCase);
            var past = hist.List().Where(h => Has(h.Name) || Has(h.SchoolYear)).Take(5)
                .Select(h => (object)new { h.Id, h.Name, h.SchoolYear, h.Date }).ToList();
            var r = s.Read(db => new
            {
                voters = db.Voters.Where(v => Has(v.Name) || v.StudentNo.Contains(t)).OrderBy(v => v.Name).Take(8)
                    .Select(v => (object)new { v.StudentNo, v.Name, v.Course, v.Year, yearLabel = Rules.YearLabel(v.Year), v.Section, v.HasVoted }).ToList(),
                candidates = db.Candidates.Where(c => Has(c.Name)).Take(8)
                    .Select(c => (object)new { c.Id, c.Name, c.Course, position = db.Positions.FirstOrDefault(p => p.Id == c.PositionId)?.Name, partylist = db.Partylists.FirstOrDefault(p => p.Id == c.PartylistId)?.Name ?? "Independent" }).ToList(),
                positions = db.Positions.Where(p => Has(p.Name)).OrderBy(p => p.Order).Take(6).Select(p => (object)new { p.Id, p.Name, scope = Rules.Scope(p) }).ToList(),
                partylists = db.Partylists.Where(p => Has(p.Name) || Has(p.Short)).Take(5).Select(p => (object)new { p.Id, p.Name, p.Color, p.Logo }).ToList(),
                programs = db.Courses.Where(c => Has(c.Code) || Has(c.Name)).Take(6).Select(c => (object)new { c.Code, c.Name, c.Dept, voters = db.Voters.Count(v => v.Course == c.Code) }).ToList(),
            });
            return Results.Ok(new { r.voters, r.candidates, r.positions, r.partylists, r.programs, history = past });
        });

        // ---------------- QR code of a voter link (Links page) ----------------
        g.MapGet("/qr.svg", (string? text) =>
        {
            var t = (text ?? "").Trim();
            if (t.Length is 0 or > 300) throw new ApiError(400, "Nothing to put in the QR code.");
            using var gen = new QRCoder.QRCodeGenerator();
            using var data = gen.CreateQrCode(t, QRCoder.QRCodeGenerator.ECCLevel.M);
            return Results.Text(new QRCoder.SvgQRCode(data).GetGraphic(10), "image/svg+xml");
        });

        // ---------------- Dropdown data (programs, levels, blocks/sections) from the database ----------------
        g.MapGet("/lookups", (Store s) => s.Read(db => new
        {
            depts = db.Courses.Select(c => c.Dept).Distinct().ToList(),
            courses = db.Courses.Select(c => new { c.Code, c.Name, c.Dept, c.Years, levels = c.Years.Select(y => new { year = y, label = Rules.YearLabel(y) }) }),
            sections = db.Voters.Select(v => (v.Course, v.Year, v.Section)).Concat(db.Candidates.Select(c => (c.Course, c.Year, c.Section)))
                .Where(x => !string.IsNullOrWhiteSpace(x.Section)).Distinct()
                .GroupBy(x => $"{x.Course}|{x.Year}").ToDictionary(x => x.Key, x => x.Select(y => y.Section).OrderBy(y => y.Length).ThenBy(y => y).ToList()),
        }));

        // ---------------- E-mail settings ----------------
        g.MapGet("/settings/email", (Mailer mail) =>
        {
            var c = mail.Current();
            return new { c.host, c.port, c.ssl, c.user, c.from, c.fromName, hasPassword = !string.IsNullOrEmpty(c.password), c.source, lastError = mail.LastError };
        });
        g.MapPut("/settings/email", (EmailSettingsReq r, AppConfig cfg, Mailer mail, Council s, ClaimsPrincipal user) =>
        {
            s.Read(db => Owner(db, user));
            var host = Check.Text(r.Host, "SMTP server", 120, required: false);
            if (host.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(host, @"^[A-Za-z0-9.\-]+$")) throw new ApiError(400, "SMTP server must be a host name like smtp.gmail.com.");
            var port = r.Port ?? 587;
            if (port is < 1 or > 65535) throw new ApiError(400, "Port must be between 1 and 65535.");
            var userName = host.Length == 0 ? "" : Check.Email(r.User);
            var from = string.IsNullOrWhiteSpace(r.From) ? userName : Check.Email(r.From);
            var old = cfg.Get<AppConfig.Smtp>(AppConfig.EmailKey);
            var pw = r.ClearPassword == true ? null : !string.IsNullOrEmpty(r.Password) ? cfg.Protect(Check.Text(r.Password, "Password", 200).Replace(" ", "")) : old?.PasswordEnc;
            if (host.Length == 0) cfg.Set<AppConfig.Smtp>(AppConfig.EmailKey, null);
            else cfg.Set(AppConfig.EmailKey, new AppConfig.Smtp(host, port, r.Ssl ?? true, userName, from, Check.Text(r.FromName, "Sender name", 80, required: false), pw));
            return Results.Ok(new { ok = true, configured = mail.Configured });
        });
        g.MapPost("/settings/email/test", async (TestEmailReq r, Mailer mail, Council s, ClaimsPrincipal user) =>
        {
            var to = Check.Email(r.To ?? s.Read(db => AuthApi.Me(db, user).Email));
            if (!mail.Configured) throw new ApiError(400, "Set up the SMTP server first.");
            await mail.Send(to, "Test e-mail from STI Student Elections", "E-mail is working", "This test message shows that admin codes and password resets will be delivered.");
            return Results.Ok(new { ok = true, to });
        });

        // ---------------- Security settings ----------------
        g.MapGet("/settings/security", (AppConfig cfg, HttpContext ctx, IConfiguration conf) =>
        {
            var gg = cfg.Get<AppConfig.OAuth>(AppConfig.GoogleKey);
            var ms = cfg.Get<AppConfig.OAuth>(AppConfig.MicrosoftKey);
            return new
            {
                options = cfg.SecurityOptions,
                adminOnlyOnThisLaptop = conf.GetValue("Voting:AdminOnlyOnThisLaptop", true),
                google = new { clientId = gg?.ClientId ?? "", hasSecret = gg?.SecretEnc != null, redirectUri = ExternalAuthApi.RedirectUri(ctx.Request, "google") },
                microsoft = new { clientId = ms?.ClientId ?? "", hasSecret = ms?.SecretEnc != null, tenant = ms?.Tenant ?? "common", redirectUri = ExternalAuthApi.RedirectUri(ctx.Request, "microsoft") },
            };
        });
        g.MapPut("/settings/security", (SecurityReq r, AppConfig cfg, Council s, ClaimsPrincipal user) =>
        {
            s.Read(db => Owner(db, user));
            var o = new AppConfig.Security(Math.Clamp(r.LockoutAttempts ?? 5, 3, 10), Math.Clamp(r.LockoutMinutes ?? 5, 1, 60),
                Math.Clamp(r.AdminIdleMinutes ?? 30, 5, 120), Math.Clamp(r.VoterIdleMinutes ?? 5, 2, 30));
            cfg.Set(AppConfig.SecurityKey, o);
            cfg.ApplySecurity();
            return o;
        });
        g.MapPut("/settings/oauth/{provider}", (string provider, OAuthReq r, AppConfig cfg, Council s, ClaimsPrincipal user) =>
        {
            s.Read(db => Owner(db, user));
            var key = provider switch { "google" => AppConfig.GoogleKey, "microsoft" => AppConfig.MicrosoftKey, _ => throw new ApiError(404, "Unknown sign-in provider.") };
            if (r.Remove == true) { cfg.Set<AppConfig.OAuth>(key, null); return Results.Ok(new { ok = true }); }
            var id = Check.Text(r.ClientId, "Client ID", 200);
            if (id.Any(char.IsWhiteSpace)) throw new ApiError(400, "The client ID can't contain spaces.");
            var tenant = Check.Text(r.Tenant, "Tenant", 80, required: false);
            if (tenant.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(tenant, @"^[A-Za-z0-9.\-]+$")) throw new ApiError(400, "Tenant must be common, organizations, consumers, or your directory ID.");
            var old = cfg.Get<AppConfig.OAuth>(key);
            var secret = !string.IsNullOrWhiteSpace(r.ClientSecret) ? cfg.Protect(Check.Text(r.ClientSecret, "Client secret", 300)) : old?.SecretEnc;
            if (secret == null) throw new ApiError(400, "Enter the client secret.");
            cfg.Set(key, new AppConfig.OAuth(id, secret, tenant.Length > 0 ? tenant : "common"));
            return Results.Ok(new { ok = true });
        });
        g.MapPost("/settings/signout-all", (AppConfig cfg, Council s, ClaimsPrincipal user) =>
        {
            s.Read(db => Owner(db, user));
            cfg.BumpSessionVersion();
            return Results.Ok(new { ok = true });
        });
    }

    internal static Admin Owner(Db db, ClaimsPrincipal user)
    {
        var me = AuthApi.Me(db, user);
        if (!me.IsOwner) throw new ApiError(403, "Only a Head Admin can change this setting.");
        return me;
    }
}
