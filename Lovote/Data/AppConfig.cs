using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace StiVoting.Data;

/// <summary>
/// Settings that admins change in the app (stored as JSON in the existing AppSettings table).
/// Secrets — the SMTP password and the Google / Microsoft client secrets — are encrypted with the
/// app's Data Protection keys before they are stored, and are never sent back to the browser.
/// </summary>
public class AppConfig
{
    public const string EmailKey = "email.smtp", SecurityKey = "security.options", SessionKey = "security.sessionVersion",
        GoogleKey = "auth.google", MicrosoftKey = "auth.microsoft";

    public record Smtp(string Host, int Port, bool Ssl, string User, string From, string FromName, string? PasswordEnc);
    public record Security(int LockoutAttempts, int LockoutMinutes, int AdminIdleMinutes, int VoterIdleMinutes);
    public record OAuth(string ClientId, string? SecretEnc, string Tenant);

    public static readonly Security DefaultSecurity = new(5, 5, 30, 5);
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    readonly Council _store;
    readonly IDataProtector _protector;
    public AppConfig(Council store, IDataProtectionProvider dp)
    {
        _store = store;
        _protector = dp.CreateProtector("StiVoting.Settings.v1");
        ApplySecurity();
    }

    public T? Get<T>(string key) where T : class => _store.Read(db =>
    {
        if (!db.Settings.TryGetValue(key, out var v)) return null;
        try { return JsonSerializer.Deserialize<T>(v, Json); } catch { return null; }
    });

    public void Set<T>(string key, T? value) where T : class => _store.Write(db =>
    {
        if (value == null) db.Settings.Remove(key); else db.Settings[key] = JsonSerializer.Serialize(value, Json);
        return 0;
    });

    public string Protect(string plain) => _protector.Protect(plain);
    public string? Unprotect(string? enc)
    {
        if (string.IsNullOrEmpty(enc)) return null;
        try { return _protector.Unprotect(enc); } catch { return null; }
    }

    public Security SecurityOptions => Get<Security>(SecurityKey) ?? DefaultSecurity;

    /// <summary>Pushes the lockout rules to the sign-in throttle.</summary>
    public void ApplySecurity()
    {
        var s = SecurityOptions;
        Throttle.Configure(s.LockoutAttempts, s.LockoutMinutes);
    }

    /// <summary>Increases when an Owner signs every admin out; older sign-in cookies stop working.</summary>
    public int SessionVersion => _store.Read(db => db.Settings.TryGetValue(SessionKey, out var v) && int.TryParse(v, out var n) ? n : 0);
    public void BumpSessionVersion() => _store.Write(db => { db.Settings[SessionKey] = (SessionVersion + 1).ToString(); return 0; });
}
