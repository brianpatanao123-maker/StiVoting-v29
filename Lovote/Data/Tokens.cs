using System.Data.Common;
using System.Security.Cryptography;

namespace StiVoting.Data;

/// <summary>
/// One-time 6-digit codes for e-mail verification and password reset (table AdminTokens).
/// Only a PBKDF2 hash of each code is stored. A code expires after 15 minutes, can be used once,
/// allows 5 wrong tries, and asking for a new code cancels the previous one.
/// All SQL here is parameterized.
/// </summary>
public class Tokens
{
    public const string VerifyEmail = "VerifyEmail", ResetPassword = "ResetPassword", Invite = "Invite";
    public static readonly TimeSpan InviteLife = TimeSpan.FromDays(7);
    static readonly TimeSpan Life = TimeSpan.FromMinutes(15);
    const int MaxTries = 5, MaxPerQuarterHour = 3;

    readonly Func<DbConnection> _connect;
    public Tokens(Func<DbConnection> connect) => _connect = connect;

    /// <summary>Makes a new code for this admin and purpose; returns the plain code (to e-mail), never stored.</summary>
    public string Create(string username, string purpose, string? ip)
    {
        var now = DateTime.UtcNow;
        using var conn = _connect();
        conn.Open();
        int recent = 0;
        Store.Query(conn, "SELECT CreatedAt FROM dbo.AdminTokens WHERE Username = @p0 AND Purpose = @p1",
            r => { if (Store.Utc(r.GetValue(0)) > now - Life) recent++; }, username, purpose);
        if (recent >= MaxPerQuarterHour) throw new ApiError(429, "Too many codes were requested. Wait 15 minutes, then try again.");

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("000000");
        using var tx = conn.BeginTransaction();
        Store.Exec(conn, tx, "UPDATE dbo.AdminTokens SET UsedAt = @p0 WHERE Username = @p1 AND Purpose = @p2 AND UsedAt IS NULL", new object?[] { now, username, purpose });
        Store.Exec(conn, tx, "INSERT INTO dbo.AdminTokens (Username, Purpose, CodeHash, CreatedAt, ExpiresAt, Attempts, RequestIp) VALUES (@p0, @p1, @p2, @p3, @p4, 0, @p5)",
            new object?[] { username, purpose, Passwords.Hash(code, 20_000), now, now + Life, Trim(ip, 45) });
        tx.Commit();
        return code;
    }

    /// <summary>True when the code is right and still valid. A right code is used up; a wrong one counts as a try.</summary>
    public bool Use(string username, string purpose, string? code)
    {
        code = (code ?? "").Trim();
        if (code.Length != 6 || !code.All(char.IsDigit)) return false;
        using var conn = _connect();
        conn.Open();
        (int id, string hash, DateTime expires, int tries)? latest = null;
        Store.Query(conn, "SELECT TokenId, CodeHash, ExpiresAt, Attempts FROM dbo.AdminTokens WHERE Username = @p0 AND Purpose = @p1 AND UsedAt IS NULL ORDER BY TokenId DESC",
            r => latest ??= (Store.Int(r, 0), Store.Str(r, 1), Store.Utc(r.GetValue(2)) ?? DateTime.MinValue, Store.Int(r, 3)), username, purpose);
        if (latest is not { } t) return false;
        var now = DateTime.UtcNow;
        if (t.expires < now || t.tries >= MaxTries)
        {
            Store.Exec(conn, null, "UPDATE dbo.AdminTokens SET UsedAt = @p0 WHERE TokenId = @p1", new object?[] { now, t.id });
            return false;
        }
        if (!Passwords.Verify(code, t.hash))
        {
            Store.Exec(conn, null, "UPDATE dbo.AdminTokens SET Attempts = Attempts + 1 WHERE TokenId = @p0", new object?[] { t.id });
            return false;
        }
        Store.Exec(conn, null, "UPDATE dbo.AdminTokens SET UsedAt = @p0 WHERE TokenId = @p1", new object?[] { now, t.id });
        return true;
    }

    // ---------------- Invitation links ----------------
    // A link holds a random 256-bit secret (not a 6-digit code), so it can't be guessed.
    // Only its hash is stored. It lasts 7 days, works once, and a new invitation cancels the old one.

    /// <summary>Makes a new invitation secret for this admin; returns the plain secret (to put in the e-mailed link).</summary>
    public string CreateInvite(string username, string? ip)
    {
        var now = DateTime.UtcNow;
        using var conn = _connect();
        conn.Open();
        int recent = 0;
        Store.Query(conn, "SELECT CreatedAt FROM dbo.AdminTokens WHERE Username = @p0 AND Purpose = @p1",
            r => { if (Store.Utc(r.GetValue(0)) > now - Life) recent++; }, username, Invite);
        if (recent >= MaxPerQuarterHour) throw new ApiError(429, "This invitation was sent 3 times in the last 15 minutes. Wait a little, then try again.");
        var secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        using var tx = conn.BeginTransaction();
        try
        {
        Store.Exec(conn, tx, "UPDATE dbo.AdminTokens SET UsedAt = @p0 WHERE Username = @p1 AND Purpose = @p2 AND UsedAt IS NULL", new object?[] { now, username, Invite });
        Store.Exec(conn, tx, "INSERT INTO dbo.AdminTokens (Username, Purpose, CodeHash, CreatedAt, ExpiresAt, Attempts, RequestIp) VALUES (@p0, @p1, @p2, @p3, @p4, 0, @p5)",
            new object?[] { username, Invite, Passwords.Hash(secret, 20_000), now, now + InviteLife, Trim(ip, 45) });
        }
        catch (DbException ex) when (ex.Message.Contains("CK_AdminTokens_Purpose") || ex.Message.Contains("CHECK constraint", StringComparison.OrdinalIgnoreCase))
        {
            throw new ApiError(500, "The database needs a small update before invitations work. Run the scripts in Database\\upgrades\\upgrade-2026-11b-invitations in SSMS (see its README).");
        }
        tx.Commit();
        return secret;
    }

    /// <summary>
    /// Checks an invitation secret. Returns its expiry when valid; null when wrong, used, cancelled or expired.
    /// With consume = true a valid secret is used up.
    /// </summary>
    public DateTime? CheckInvite(string username, string? secret, bool consume)
    {
        secret = (secret ?? "").Trim();
        if (secret.Length < 40 || secret.Length > 60 || !secret.All(c => char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_')) return null;
        using var conn = _connect();
        conn.Open();
        (int id, string hash, DateTime expires, int tries)? latest = null;
        Store.Query(conn, "SELECT TokenId, CodeHash, ExpiresAt, Attempts FROM dbo.AdminTokens WHERE Username = @p0 AND Purpose = @p1 AND UsedAt IS NULL ORDER BY TokenId DESC",
            r => latest ??= (Store.Int(r, 0), Store.Str(r, 1), Store.Utc(r.GetValue(2)) ?? DateTime.MinValue, Store.Int(r, 3)), username, Invite);
        if (latest is not { } t) return null;
        var now = DateTime.UtcNow;
        if (t.expires < now || t.tries >= MaxTries) return null;
        if (!Passwords.Verify(secret, t.hash))
        {
            Store.Exec(conn, null, "UPDATE dbo.AdminTokens SET Attempts = Attempts + 1 WHERE TokenId = @p0", new object?[] { t.id });
            return null;
        }
        if (consume) Store.Exec(conn, null, "UPDATE dbo.AdminTokens SET UsedAt = @p0 WHERE TokenId = @p1", new object?[] { now, t.id });
        return t.expires;
    }

    /// <summary>When the open invitation for this admin expires (null if none).</summary>
    public DateTime? InviteExpiry(string username)
    {
        using var conn = _connect();
        conn.Open();
        DateTime? e = null;
        Store.Query(conn, "SELECT ExpiresAt FROM dbo.AdminTokens WHERE Username = @p0 AND Purpose = @p1 AND UsedAt IS NULL ORDER BY TokenId DESC",
            r => e ??= Store.Utc(r.GetValue(0)), username, Invite);
        return e > DateTime.UtcNow ? e : null;
    }

    static string? Trim(string? s, int max) => s == null ? null : s.Length > max ? s[..max] : s;
}
