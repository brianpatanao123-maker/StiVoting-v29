using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using StiVoting.Data;

namespace StiVoting.Api;

/// <summary>
/// "Continue with Google" / "Continue with Microsoft" for admins (OpenID Connect, authorization-code flow with PKCE).
/// It only proves who the person is: the e-mail must already belong to an active admin account
/// (created by sign-up + Owner approval, or given access by an Owner). No new accounts are made here.
/// The client ID and secret are entered in Settings → Security settings.
/// </summary>
public static class ExternalAuthApi
{
    record Provider(string Key, string Name, string AuthUrl, string TokenUrl);
    /// <summary>LinkUser is set when a signed-in admin started from My profile → Link. It rides in this encrypted
    /// cookie because the sign-in cookie is SameSite=Strict and isn't sent when Google / Microsoft sends the person back.</summary>
    record Pending(string Provider, string State, string Verifier, string Nonce, DateTime Expires, string? LinkUser = null);

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    const string Cookie = "sti_oauth";

    static Provider? Find(string key, AppConfig cfg)
    {
        if (key == "google") return new("google", "Google", "https://accounts.google.com/o/oauth2/v2/auth", "https://oauth2.googleapis.com/token");
        if (key == "microsoft")
        {
            var tenant = cfg.Get<AppConfig.OAuth>(AppConfig.MicrosoftKey)?.Tenant;
            tenant = string.IsNullOrWhiteSpace(tenant) ? "common" : tenant;
            return new("microsoft", "Microsoft", $"https://login.microsoftonline.com/{Uri.EscapeDataString(tenant)}/oauth2/v2.0/authorize",
                $"https://login.microsoftonline.com/{Uri.EscapeDataString(tenant)}/oauth2/v2.0/token");
        }
        return null;
    }

    static AppConfig.OAuth? Settings(string key, AppConfig cfg) =>
        cfg.Get<AppConfig.OAuth>(key == "google" ? AppConfig.GoogleKey : AppConfig.MicrosoftKey) is { } o && !string.IsNullOrWhiteSpace(o.ClientId) && o.SecretEnc != null ? o : null;

    /// <summary>The exact address to register in Google Cloud / Microsoft Entra as the redirect URI.</summary>
    public static string RedirectUri(HttpRequest req, string provider) => $"{req.Scheme}://{req.Host}/api/admin/oauth/{provider}/callback";

    public static void MapExternalAuthApi(this WebApplication app)
    {
        // Which buttons to show on the sign-in page.
        app.MapGet("/api/admin/oauth/providers", (AppConfig cfg) => new
        {
            google = Settings("google", cfg) != null,
            microsoft = Settings("microsoft", cfg) != null,
        });

        app.MapGet("/api/admin/oauth/{provider}/start", (string provider, bool? link, AppConfig cfg, Council store, IDataProtectionProvider dp, HttpContext ctx) =>
        {
            var p = Find(provider, cfg);
            var s = p == null ? null : Settings(provider, cfg);
            if (p == null || s == null) return link == true ? ToProfile(error: $"{(p?.Name ?? "This")} sign-in isn't set up yet. A Head Admin can set it up in Settings → Security.")
                : Back($"{(p?.Name ?? "This")} sign-in isn't set up yet. A Head Admin can set it up in Settings → Security settings.");

            // Linking needs a signed-in admin; the account to link is remembered in the encrypted cookie.
            string? linkUser = null;
            if (link == true)
            {
                linkUser = ctx.User.IsInRole("admin") ? store.Read(db => db.Admins.FirstOrDefault(a => a.Username.Equals(ctx.User.Identity?.Name, StringComparison.OrdinalIgnoreCase) && a.Status == "Active")?.Username) : null;
                if (linkUser == null) return Back("Sign in first, then link your account from My profile.");
            }
            var pending = new Pending(p.Key, Rand(24), Rand(48), Rand(24), DateTime.UtcNow.AddMinutes(10), linkUser);
            ctx.Response.Cookies.Append(Cookie, dp.CreateProtector("StiVoting.OAuth").Protect(JsonSerializer.Serialize(pending)),
                new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax, MaxAge = TimeSpan.FromMinutes(10), Path = "/api/admin/oauth" });
            var challenge = B64Url(SHA256.HashData(Encoding.ASCII.GetBytes(pending.Verifier)));
            var url = $"{p.AuthUrl}?response_type=code&client_id={Uri.EscapeDataString(s.ClientId)}&redirect_uri={Uri.EscapeDataString(RedirectUri(ctx.Request, p.Key))}" +
                      $"&scope={Uri.EscapeDataString("openid email profile")}&state={pending.State}&nonce={pending.Nonce}&code_challenge={challenge}&code_challenge_method=S256&prompt=select_account";
            return Results.Redirect(url);
        });

        app.MapGet("/api/admin/oauth/{provider}/callback", async (string provider, string? code, string? state, string? error,
            AppConfig cfg, Council store, IDataProtectionProvider dp, HttpContext ctx) =>
        {
            var p = Find(provider, cfg);
            var s = p == null ? null : Settings(provider, cfg);
            if (p == null || s == null) return Back("This sign-in option isn't set up.");
            if (!string.IsNullOrEmpty(error)) return Back(error == "access_denied" ? "Sign-in was cancelled." : $"{p.Name} sign-in didn't finish ({Clip(error)}).");

            Pending? pending = null;
            try
            {
                if (ctx.Request.Cookies.TryGetValue(Cookie, out var raw))
                    pending = JsonSerializer.Deserialize<Pending>(dp.CreateProtector("StiVoting.OAuth").Unprotect(raw));
            }
            catch { /* tampered or old cookie */ }
            ctx.Response.Cookies.Delete(Cookie, new CookieOptions { Path = "/api/admin/oauth" });
            if (pending == null || pending.Provider != p.Key || pending.Expires < DateTime.UtcNow || string.IsNullOrEmpty(state) ||
                !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(state), Encoding.ASCII.GetBytes(pending.State)) || string.IsNullOrEmpty(code))
                return Back("The sign-in took too long or came from another window. Please try again.");

            // Exchange the code for tokens directly with Google / Microsoft over HTTPS.
            JsonElement tokens;
            try
            {
                var res = await Http.PostAsync(p.TokenUrl, new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = RedirectUri(ctx.Request, p.Key),
                    ["client_id"] = s.ClientId, ["client_secret"] = cfg.Unprotect(s.SecretEnc) ?? "", ["code_verifier"] = pending.Verifier,
                }));
                tokens = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;
                if (!res.IsSuccessStatusCode) return Back($"{p.Name} refused the sign-in ({Clip(tokens.TryGetProperty("error", out var e) ? e.GetString() : res.StatusCode.ToString())}). Check the client ID and secret in Security settings.");
            }
            catch (Exception ex) { Console.WriteLine($"[oauth] {p.Name}: {ex.Message}"); return Back($"Couldn't reach {p.Name}. Check the internet connection."); }

            // The ID token came straight from the provider's token endpoint over TLS, so its claims can be read here.
            if (!tokens.TryGetProperty("id_token", out var idt)) return Back($"{p.Name} didn't return an identity.");
            JsonElement claims;
            try { claims = JsonDocument.Parse(B64UrlDecode(idt.GetString()!.Split('.')[1])).RootElement; }
            catch { return Back($"{p.Name} returned an identity we couldn't read."); }

            string Str(string name) => claims.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
            var aud = claims.TryGetProperty("aud", out var a) ? (a.ValueKind == JsonValueKind.Array ? a.EnumerateArray().Select(x => x.GetString()).ToArray() : new[] { a.GetString() }) : Array.Empty<string?>();
            var exp = claims.TryGetProperty("exp", out var ex2) && ex2.TryGetInt64(out var secs) ? DateTimeOffset.FromUnixTimeSeconds(secs).UtcDateTime : DateTime.MinValue;
            var iss = Str("iss");
            bool issOk = p.Key == "google" ? iss is "https://accounts.google.com" or "accounts.google.com" : iss.StartsWith("https://login.microsoftonline.com/");
            if (!aud.Contains(s.ClientId) || exp < DateTime.UtcNow.AddMinutes(-2) || !issOk || Str("nonce") != pending.Nonce)
                return Back($"The {p.Name} identity didn't pass the security checks. Please try again.");

            var email = (p.Key == "google" ? Str("email") : (Str("email") is { Length: > 0 } m ? m : Str("preferred_username"))).Trim().ToLowerInvariant();
            var sub = Str("sub");
            if (sub.Length == 0) return pending.LinkUser != null ? ToProfile(error: $"{p.Name} didn't return an account ID.") : Back($"{p.Name} didn't return an account ID.");

            // ---- Linking from My profile ----
            if (pending.LinkUser != null)
            {
                try
                {
                    store.Write(db =>
                    {
                        var me = db.Admins.FirstOrDefault(a => a.Username == pending.LinkUser && a.Status == "Active") ?? throw new ApiError(401, "Sign in again, then link your account.");
                        var other = ProfileApi.LinkedTo(db, p.Key, sub);
                        if (other != null && other != me.Username) throw new ApiError(409, $"This {p.Name} account is already linked to another admin.");
                        if (email.Length > 0 && db.Admins.Any(a => a.Username != me.Username && a.Email == email)) throw new ApiError(409, $"{email} is another admin's e-mail, so it can't be linked to your account.");
                        ProfileApi.SetLink(db, me.Username, p.Key, new ProfileApi.Linked(sub, email, DateTime.UtcNow));
                        return 0;
                    });
                }
                catch (ApiError e) { return ToProfile(error: e.Message); }
                Console.WriteLine($"[oauth] {pending.LinkUser} linked a {p.Name} account.");
                return ToProfile(linked: p.Key);
            }

            // ---- Signing in: a linked account first, otherwise the admin e-mail ----
            var linkedUser = store.Read(db => ProfileApi.LinkedTo(db, p.Key, sub));
            if (linkedUser == null)
            {
                if (p.Key == "google" && !(claims.TryGetProperty("email_verified", out var ev) && (ev.ValueKind == JsonValueKind.True || ev.GetString() == "true")))
                    return Back("This Google account's e-mail isn't verified.");
                if (email.Length == 0 || !email.Contains('@')) return Back($"{p.Name} didn't share an e-mail address.");
            }

            var admin = store.Read(db => linkedUser != null ? db.Admins.FirstOrDefault(x => x.Username == linkedUser) : db.Admins.FirstOrDefault(x => x.Email == email));
            if (admin == null) return Back($"{email} doesn't have admin access. Ask a Head Admin to invite this e-mail, or link this {p.Name} account from My profile.");
            if (admin.Status == "Pending") return Back("Your account is waiting for a Head Admin to approve it.");
            if (admin.Status == "Invited")
            {
                // A Head Admin already gave this e-mail access, and the provider just proved the person owns it.
                store.Write(db => { var x = db.Admins.First(y => y.Username == admin.Username); x.Status = "Active"; x.EmailVerified = true; if (x.Name.Length == 0) x.Name = Str("name"); return 0; });
            }
            else if (admin.Status != "Active") return Back("This admin account is turned off. Ask a Head Admin to turn it back on.");

            // Signing in by e-mail only confirms that e-mail; a linked account may use another address.
            store.Write(db => { var x = db.Admins.First(y => y.Username == admin.Username); x.LastLoginAt = DateTime.UtcNow; if (linkedUser == null) x.EmailVerified = true; return 0; });
            await ProfileApi.SignInAdmin(ctx, store, cfg, admin.Username, p.Key);
            Console.WriteLine($"[oauth] {admin.Username} signed in with {p.Name}.");
            return Results.Redirect("/admin/login.html?welcome=1");
        });
    }

    static IResult Back(string message) => Results.Redirect("/admin/login.html?error=" + Uri.EscapeDataString(message) + "#login");
    static IResult ToProfile(string? linked = null, string? error = null) =>
        Results.Redirect("/admin/profile.html?" + (linked != null ? "linked=" + linked : "error=" + Uri.EscapeDataString(error ?? "")) + "#account");
    static string Rand(int bytes) => B64Url(RandomNumberGenerator.GetBytes(bytes));
    static string B64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    static byte[] B64UrlDecode(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }
    static string Clip(string? s) => new string((s ?? "").Where(c => char.IsLetterOrDigit(c) || c is '_' or ' ' or '.').Take(60).ToArray());
}
