using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using StiVoting.Data;

namespace StiVoting.Api;

/// <summary>
/// "My profile" for a signed-in admin: photo, name, recent sign-ins and "sign out my other devices".
/// Stored as one JSON row per admin in the existing AppSettings table (key admin.profile.{username}),
/// so the database structure does not change.
/// </summary>
public static class ProfileApi
{
    public record SignInEntry(DateTime At, string Via, string Device, string Ip);
    /// <summary>A Google or Microsoft account linked from My profile. Sub is the provider's permanent account ID.</summary>
    public record Linked(string Sub, string Email, DateTime At);
    public record Profile(string? Photo, int Sv, List<SignInEntry> SignIns, Dictionary<string, Linked>? Links = null);
    public record NameReq(string? Name);
    public record UsernameReq(string? Username, string? Password);

    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static string Key(string username) => "admin.profile." + new string(username.ToLowerInvariant().Where(c => !char.IsWhiteSpace(c)).ToArray());

    public static Profile Get(Db db, string username)
    {
        if (db.Settings.TryGetValue(Key(username), out var v))
            try { var p = JsonSerializer.Deserialize<Profile>(v, Json); if (p != null) return p with { SignIns = p.SignIns ?? new() }; } catch { }
        return new Profile(null, 0, new());
    }
    static void Put(Db db, string username, Profile p) => db.Settings[Key(username)] = JsonSerializer.Serialize(p, Json);

    /// <summary>Signs an admin in, records the sign-in, and stamps the cookie with both session versions.</summary>
    public static async Task SignInAdmin(HttpContext ctx, Store store, AppConfig cfg, string username, string via)
    {
        var device = Device(ctx.Request.Headers.UserAgent.ToString());
        var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "";
        var sv = cfg.SessionVersion;
        var mine = store.Write(db =>
        {
            var p = Get(db, username);
            var list = new List<SignInEntry> { new(DateTime.UtcNow, via, device, ip) };
            list.AddRange(p.SignIns.Take(7));
            Put(db, username, p with { SignIns = list });
            return p.Sv;
        });
        ctx.Response.Cookies.Delete(Elections.Cookie);   // everyone starts in the council's election
        await Issue(ctx, username, sv, mine, via);
    }

    static Task Issue(HttpContext ctx, string username, int sv, int mine, string via)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, username), new(ClaimTypes.Role, "admin"),
            new("sv", sv.ToString()), new("asv", mine.ToString()), new("via", via),
            new("iat", DateTime.UtcNow.ToString("o")),
        };
        var id = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(id));
    }

    /// <summary>True when this admin's cookie is older than their last "sign out other devices".</summary>
    public static bool IsRevoked(Db db, ClaimsPrincipal user)
    {
        var p = Get(db, user.Identity?.Name ?? "");
        return (user.FindFirst("asv")?.Value ?? "0") != p.Sv.ToString();
    }

    public static void Forget(Db db, string username) => db.Settings.Remove(Key(username));

    /// <summary>Links (or with null, unlinks) a Google / Microsoft account to this admin.</summary>
    public static void SetLink(Db db, string username, string provider, Linked? link)
    {
        var p = Get(db, username);
        var links = new Dictionary<string, Linked>(p.Links ?? new());
        if (link == null) links.Remove(provider); else links[provider] = link;
        Put(db, username, p with { Links = links });
    }

    /// <summary>The admin a Google / Microsoft account is linked to, if any.</summary>
    public static string? LinkedTo(Db db, string provider, string sub) =>
        db.Admins.FirstOrDefault(a => Get(db, a.Username).Links?.GetValueOrDefault(provider)?.Sub == sub)?.Username;

    public static void MapProfileApi(this WebApplication app)
    {
        var g = app.MapGroup("/api/admin/profile").RequireAuthorization("admin");

        g.MapGet("/", (Council s, AppConfig cfg, ClaimsPrincipal user, HttpContext ctx) =>
        {
            var google = cfg.Get<AppConfig.OAuth>(AppConfig.GoogleKey);
            var microsoft = cfg.Get<AppConfig.OAuth>(AppConfig.MicrosoftKey);
            return s.Read(db =>
            {
                var a = AuthApi.Me(db, user);
                var p = Get(db, a.Username);
                DateTime.TryParse(user.FindFirst("iat")?.Value, null, System.Globalization.DateTimeStyles.RoundtripKind, out var since);
                return new
                {
                    a.Username, a.Name, a.Email, a.EmailVerified, a.Role, isOwner = a.IsOwner, a.Status,
                    a.CreatedAt, a.ApprovedBy, a.ApprovedAt, a.LastLoginAt,
                    p.Photo,
                    current = new { device = Device(ctx.Request.Headers.UserAgent.ToString()), via = user.FindFirst("via")?.Value ?? "password", since = since == default ? (DateTime?)null : since },
                    signIns = p.SignIns,
                    providers = new { google = !string.IsNullOrEmpty(google?.ClientId), microsoft = !string.IsNullOrEmpty(microsoft?.ClientId) },
                    links = (p.Links ?? new()).ToDictionary(kv => kv.Key, kv => new { kv.Value.Email, kv.Value.At }),
                };
            });
        });

        g.MapPut("/", (NameReq req, Council s, ClaimsPrincipal user) =>
        {
            var name = Check.Text(req.Name, "Full name", 100);
            return s.Write(db => { var a = AuthApi.Me(db, user); a.Name = name; return new { a.Name }; });
        });

        // Change my username (asks for the password, like changing the e-mail). This browser gets a new
        // cookie with the new name; other browsers signed in as me are signed out on their next click.
        g.MapPut("/username", async (UsernameReq req, Council s, AppConfig cfg, ClaimsPrincipal user, HttpContext ctx) =>
        {
            var (from, to) = s.Read(db =>
            {
                var a = AuthApi.Me(db, user);
                if (!Passwords.Verify(req.Password ?? "", a.PasswordHash)) throw new ApiError(400, "Password is incorrect.");
                return (a.Username, AuthApi.CheckUsername(db, req.Username, a.Username));
            });
            AuthApi.Rename(s, from, to);
            var mine = s.Read(db => Get(db, to).Sv);
            await Issue(ctx, to, cfg.SessionVersion, mine, user.FindFirst("via")?.Value ?? "password");
            return Results.Ok(new { username = to });
        });

        g.MapDelete("/link/{provider}", (string provider, Council s, ClaimsPrincipal user) =>
        {
            if (provider is not ("google" or "microsoft")) throw new ApiError(404, "Unknown sign-in option.");
            s.Write(db => { SetLink(db, AuthApi.Me(db, user).Username, provider, null); return 0; });
            return Results.Ok(new { ok = true });
        });

        g.MapPost("/photo", async (HttpRequest req, Council s, ClaimsPrincipal user, IWebHostEnvironment env) =>
        {
            var username = s.Read(db => AuthApi.Me(db, user).Username);
            var form = await req.ReadFormAsync();
            var url = await Uploads.SaveImage(form.Files.FirstOrDefault(), env.WebRootPath, "admin", 5);
            var old = s.Write(db => { var p = Get(db, username); Put(db, username, p with { Photo = url }); return p.Photo; });
            Uploads.Delete(old, env.WebRootPath);
            return Results.Ok(new { photo = url });
        });

        g.MapDelete("/photo", (Council s, ClaimsPrincipal user, IWebHostEnvironment env) =>
        {
            var old = s.Write(db => { var a = AuthApi.Me(db, user); var p = Get(db, a.Username); Put(db, a.Username, p with { Photo = null }); return p.Photo; });
            Uploads.Delete(old, env.WebRootPath);
            return Results.Ok(new { ok = true });
        });

        // Every other browser signed in as me is signed out; this one gets a fresh cookie.
        g.MapPost("/signout-others", async (Council s, AppConfig cfg, ClaimsPrincipal user, HttpContext ctx) =>
        {
            var (username, mine) = s.Write(db =>
            {
                var a = AuthApi.Me(db, user);
                var p = Get(db, a.Username);
                var next = p.Sv + 1;
                Put(db, a.Username, p with { Sv = next, SignIns = p.SignIns.Take(1).ToList() });
                return (a.Username, next);
            });
            await Issue(ctx, username, cfg.SessionVersion, mine, user.FindFirst("via")?.Value ?? "password");
            return Results.Ok(new { ok = true });
        });
    }

    /// <summary>"Edge on Windows" from a User-Agent string.</summary>
    public static string Device(string ua)
    {
        if (string.IsNullOrWhiteSpace(ua)) return "Unknown browser";
        string browser = ua.Contains("Edg/") ? "Edge" : ua.Contains("OPR/") ? "Opera" : ua.Contains("Firefox/") ? "Firefox"
            : ua.Contains("Chrome/") ? "Chrome" : ua.Contains("Safari/") ? "Safari" : "Browser";
        string os = ua.Contains("Windows") ? "Windows" : ua.Contains("Android") ? "Android" : ua.Contains("iPhone") || ua.Contains("iPad") ? "iOS"
            : ua.Contains("Mac OS") ? "macOS" : ua.Contains("Linux") ? "Linux" : "another system";
        return $"{browser} on {os}";
    }
}
