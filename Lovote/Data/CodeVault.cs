using Microsoft.AspNetCore.DataProtection;

namespace StiVoting.Data;

/// <summary>
/// Encrypts voting codes so admins can view them. Keys live in App_Data/keys.
/// Login still checks the PBKDF2 hash; the encrypted copy is only for display.
/// </summary>
public class CodeVault
{
    readonly IDataProtector _p;
    public CodeVault(IDataProtectionProvider provider) => _p = provider.CreateProtector("StiVoting.VoterCodes.v1");

    public string Protect(string code) => _p.Protect(code);

    public string? Reveal(string? enc)
    {
        if (string.IsNullOrEmpty(enc)) return null;
        try { return _p.Unprotect(enc); } catch { return null; }
    }

    /// <summary>Gives every student on the campus list without one a voting code the admin can view. Runs at startup.</summary>
    public void EnsureCodes(Store store)
    {
        var missing = store.Read(db => db.Students.Where(v => v.CodeEnc == null).Select(v => v.StudentNo).ToList());
        if (missing.Count == 0) return;
        Console.WriteLine($"[codes] Creating voting codes for {missing.Count} voters…");
        // Hashing is slow on purpose, so do it in parallel and outside the database lock.
        var made = new System.Collections.Concurrent.ConcurrentDictionary<string, (string hash, string enc)>();
        Parallel.ForEach(missing, sn =>
        {
            var code = Passwords.NewCode();
            made[sn] = (Passwords.Hash(code, 10_000), Protect(code));
        });
        store.Write(db =>
        {
            foreach (var v in db.Students.Where(v => v.CodeEnc == null))
                if (made.TryGetValue(v.StudentNo, out var c)) { v.CodeHash = c.hash; v.CodeEnc = c.enc; }
            return 0;
        });
        Console.WriteLine("[codes] Done.");
    }
}
