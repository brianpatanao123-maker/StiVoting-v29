namespace StiVoting.Data;

/// <summary>Saves uploaded images safely: checks the real file type (not just the name), size, and uses a random file name.</summary>
public static class Uploads
{
    public static async Task<string> SaveImage(IFormFile? file, string webRoot, string prefix, int maxMb = 5)
    {
        if (file == null || file.Length == 0) throw new ApiError(400, "Choose an image to upload.");
        if (file.Length > maxMb * 1024L * 1024L) throw new ApiError(400, $"The image must be {maxMb} MB or smaller.");
        var head = new byte[12];
        await using (var s = file.OpenReadStream()) { int n = 0, r; while (n < head.Length && (r = await s.ReadAsync(head.AsMemory(n))) > 0) n += r; }
        var ext = Sniff(head) ?? throw new ApiError(400, "Use a JPG, PNG, GIF or WEBP image.");
        var dir = Path.Combine(webRoot, "uploads");
        Directory.CreateDirectory(dir);
        var name = $"{prefix}-{Guid.NewGuid():N}{ext}";
        await using (var fs = File.Create(Path.Combine(dir, name))) await file.CopyToAsync(fs);
        return "/uploads/" + name;
    }

    /// <summary>Deletes a file we uploaded earlier (only inside wwwroot/uploads).</summary>
    public static void Delete(string? url, string webRoot)
    {
        if (string.IsNullOrEmpty(url) || !url.StartsWith("/uploads/")) return;
        try
        {
            var root = Path.GetFullPath(Path.Combine(webRoot, "uploads")) + Path.DirectorySeparatorChar;
            var path = Path.GetFullPath(Path.Combine(webRoot, url.TrimStart('/')));
            if (path.StartsWith(root) && File.Exists(path)) File.Delete(path);
        }
        catch { /* a leftover file is harmless */ }
    }

    static string? Sniff(byte[] b)
    {
        if (b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return ".jpg";
        if (b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return ".png";
        if (b[0] == 'G' && b[1] == 'I' && b[2] == 'F' && b[3] == '8' && (b[4] == '7' || b[4] == '9') && b[5] == 'a') return ".gif";
        if (b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return ".webp";
        return null;
    }
}

/// <summary>Shared input checks. Every value from a form is trimmed and length-checked on the server.</summary>
public static class Check
{
    static readonly System.Text.RegularExpressions.Regex EmailRx = new(@"^[A-Za-z0-9._%+\-]{1,64}@[A-Za-z0-9.\-]{1,190}\.[A-Za-z]{2,24}$");
    static readonly System.Text.RegularExpressions.Regex HexRx = new("^#[0-9a-fA-F]{6}$");

    public static string Text(string? s, string label, int max, bool required = true)
    {
        var t = (s ?? "").Trim();
        if (required && t.Length == 0) throw new ApiError(400, $"{label} is required.");
        if (t.Length > max) throw new ApiError(400, $"{label} is too long (max {max} characters).");
        if (t.Any(c => char.IsControl(c) && c != '\n' && c != '\r' && c != '\t')) throw new ApiError(400, $"{label} contains characters that aren't allowed.");
        return t;
    }

    public static string Email(string? s)
    {
        var e = (s ?? "").Trim().ToLowerInvariant();
        if (e.Length > 254 || !EmailRx.IsMatch(e) || e.Contains("..")) throw new ApiError(400, "Enter a valid e-mail address.");
        return e;
    }

    public static string Password(string? pw, string? email = null)
    {
        pw ??= "";
        if (pw.Length < 8) throw new ApiError(400, "Use at least 8 characters for the password.");
        if (pw.Length > 128) throw new ApiError(400, "The password is too long (max 128 characters).");
        if (!pw.Any(char.IsLetter) || !pw.Any(char.IsDigit)) throw new ApiError(400, "Use at least one letter and one number in the password.");
        if (email != null && pw.Equals(email, StringComparison.OrdinalIgnoreCase)) throw new ApiError(400, "Don't use your e-mail address as the password.");
        return pw;
    }

    public static string Hex(string? s, string label)
    {
        var t = (s ?? "").Trim();
        if (!HexRx.IsMatch(t)) throw new ApiError(400, $"{label} must be a color like #0072BC.");
        return t.ToUpperInvariant();
    }

    public static string Date(string? s, string label)
    {
        if (!DateTime.TryParseExact(s, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out _))
            throw new ApiError(400, $"{label} must be a date.");
        return s!;
    }

    /// <summary>Election days: 1 to 31 different dates, in order.</summary>
    public static List<string> Days(string[]? days)
    {
        var list = (days ?? Array.Empty<string>()).Select(d => Date(d, "Election day")).Distinct().OrderBy(d => d, StringComparer.Ordinal).ToList();
        if (list.Count is < 1 or > 31) throw new ApiError(400, "Choose 1 to 31 election days.");
        return list;
    }

    public static string Time(string? s, string label)
    {
        if (!TimeSpan.TryParseExact(s, @"hh\:mm", System.Globalization.CultureInfo.InvariantCulture, out _)) throw new ApiError(400, $"{label} must be a time like 08:00.");
        return s!;
    }
}
