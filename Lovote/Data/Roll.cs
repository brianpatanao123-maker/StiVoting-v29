using System.Globalization;
using System.Text;
using System.Text.Json;
using StiVoting.Api;

namespace StiVoting.Data;

/// <summary>
/// Who can vote in an election. "all" = everyone on the campus list; "match" = students who fit every
/// group that has something ticked (department, program, level, section); "pick" = only hand-picked students.
/// Include adds hand-picked students on top; Exclude leaves students out.
/// </summary>
public record VoterRule(string Mode, List<string> Depts, List<string> Courses, List<int> Years, List<string> Sections, List<string> Include, List<string> Exclude)
{
    public static VoterRule All => new("all", new(), new(), new(), new(), new(), new());

    public bool Matches(Voter s)
    {
        if (Exclude.Contains(s.StudentNo)) return false;
        if (Include.Contains(s.StudentNo)) return true;
        return Mode switch
        {
            "all" => true,
            "match" => (Depts.Count == 0 || Depts.Contains(s.Dept)) && (Courses.Count == 0 || Courses.Contains(s.Course))
                && (Years.Count == 0 || Years.Contains(s.Year)) && (Sections.Count == 0 || Sections.Contains(s.Section)),
            _ => false,   // "pick": only the hand-picked
        };
    }

    /// <summary>Checks and tidies a rule sent by the admin page.</summary>
    public VoterRule Clean()
    {
        if (Mode is not ("all" or "match" or "pick")) throw new ApiError(400, "Choose who can vote.");
        List<string> ids(List<string>? l) => (l ?? new()).Select(x => (x ?? "").Trim()).Where(x => x.Length > 0).Distinct().Take(20_000).ToList();
        var r = this with { Depts = ids(Depts), Courses = ids(Courses), Years = (Years ?? new()).Distinct().ToList(), Sections = ids(Sections), Include = ids(Include), Exclude = ids(Exclude) };
        if (r.Include.Concat(r.Exclude).Any(x => x.Length != 11 || !x.All(char.IsDigit))) throw new ApiError(400, "A hand-picked Voter ID isn't valid.");
        return r;
    }
}

public static class Roll
{
    public const string RuleKey = "election.voters";
    /// <summary>Students' school e-mail: surname.number@ this domain (for example codillo.410164@legazpi.sti.edu.ph).</summary>
    public const string EmailDomain = "legazpi.sti.edu.ph";
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The election's conditions. Older elections without any: the council takes everyone; an organization keeps the voters it already had.</summary>
    public static VoterRule RuleOf(Db db, bool council)
    {
        if (db.Settings.TryGetValue(RuleKey, out var json))
            try { return JsonSerializer.Deserialize<VoterRule>(json, Json) ?? VoterRule.All; } catch { }
        return council || db.Voters.Count == 0 ? VoterRule.All : VoterRule.All with { Mode = "pick", Include = db.Voters.Select(v => v.StudentNo).ToList() };
    }

    public static void SetRule(Db db, VoterRule rule) => db.Settings[RuleKey] = JsonSerializer.Serialize(rule, Json);

    /// <summary>
    /// Makes db.Voters (this election's voters) match the campus list and the rule. Students who already voted
    /// here always stay, so a ballot is never lost. Call inside Store.Write. Returns how many can vote.
    /// </summary>
    public static int Sync(Db db, List<Voter> campus, List<Course> courses, bool council)
    {
        var rule = RuleOf(db, council);
        var target = campus.Where(rule.Matches).ToDictionary(s => s.StudentNo);
        // An organization's own program list may be older than the campus one; its voters need their program in it.
        foreach (var c in courses.Where(c => target.Values.Any(s => s.Course == c.Code) && db.Courses.All(x => x.Code != c.Code)))
            db.Courses.Add(new Course { Code = c.Code, Name = c.Name, Dept = c.Dept, Years = c.Years.ToList() });
        db.Voters.RemoveAll(v => !v.HasVoted && !target.ContainsKey(v.StudentNo));
        var have = db.Voters.ToDictionary(v => v.StudentNo);
        foreach (var s in target.Values)
        {
            if (have.TryGetValue(s.StudentNo, out var v))
            {
                if (!v.HasVoted) { v.Name = s.Name; v.Course = s.Course; v.Dept = s.Dept; v.Year = s.Year; v.Section = s.Section; }
                continue;
            }
            // Codes live on the campus list; this list only records who voted here.
            var nv = new Voter { StudentNo = s.StudentNo, Name = s.Name, Course = s.Course, Dept = s.Dept, Year = s.Year, Section = s.Section, CodeHash = "" };
            Rules.RestorePriorVote(db, nv);
            db.Voters.Add(nv);
        }
        return db.Voters.Count;
    }

    /// <summary>"CODILLO, JUAN" + 02000410164 → codillo.410164@legazpi.sti.edu.ph. Two-word surnames are joined (DELA CRUZ → delacruz).</summary>
    public static string? SchoolEmail(string name, string studentNo)
    {
        var surname = name.Contains(',') ? name[..name.IndexOf(',')] : name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";
        var plain = new StringBuilder();
        foreach (var ch in surname.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark && char.IsAsciiLetter(ch)) plain.Append(char.ToLowerInvariant(ch));
        var number = studentNo.Length == 11 && studentNo.StartsWith("02000") ? studentNo[5..] : studentNo;
        return plain.Length == 0 || number.Length == 0 ? null : $"{plain}.{number}@{EmailDomain}";
    }

    /// <summary>A 6-digit LRN becomes the Voter ID (02000 + LRN); an 11-digit Voter ID stays as it is.</summary>
    public static string VoterId(string typed)
    {
        var t = (typed ?? "").Trim().Replace(" ", "").Replace("-", "");
        return t.Length == 6 && t.All(char.IsDigit) ? "02000" + t : t;
    }
}
