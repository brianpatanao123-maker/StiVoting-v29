using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace StiVoting.Data;

/// <summary>PBKDF2-SHA256 hashing for admin passwords and voter codes. Format: iterations.salt.hash</summary>
public static class Passwords
{
    public static string Hash(string secret, int iterations = 100_000)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(secret, salt, iterations, HashAlgorithmName.SHA256, 32);
        return $"{iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string secret, string stored)
    {
        var parts = stored.Split('.');
        if (parts.Length != 3 || !int.TryParse(parts[0], out var it)) return false;
        var salt = Convert.FromBase64String(parts[1]);
        var expected = Convert.FromBase64String(parts[2]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(secret, salt, it, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    /// <summary>Readable voting code, e.g. K7QM-4XPA (no 0/O/1/I).</summary>
    public static string NewCode()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<char> c = stackalloc char[9];
        for (int i = 0; i < 9; i++) c[i] = i == 4 ? '-' : chars[RandomNumberGenerator.GetInt32(chars.Length)];
        return new string(c);
    }
}

/// <summary>Locks a login key for 5 minutes after 5 failed attempts.</summary>
public static class Throttle
{
    static readonly ConcurrentDictionary<string, (int fails, DateTime until)> _map = new();
    static int _attempts = 5, _minutes = 5;
    public static int LockMinutes => _minutes;

    /// <summary>Set from Settings → Security: wrong tries allowed, and how long the lock lasts.</summary>
    public static void Configure(int attempts, int minutes) { _attempts = Math.Clamp(attempts, 3, 10); _minutes = Math.Clamp(minutes, 1, 60); }

    public static bool IsLocked(string key) =>
        _map.TryGetValue(key, out var s) && s.until > DateTime.UtcNow;

    public static void Fail(string key) =>
        _map.AddOrUpdate(key, (1, DateTime.MinValue), (_, s) =>
        {
            var f = s.fails + 1;
            return f >= _attempts ? (0, DateTime.UtcNow.AddMinutes(_minutes)) : (f, DateTime.MinValue);
        });

    public static void Reset(string key) => _map.TryRemove(key, out _);
}
