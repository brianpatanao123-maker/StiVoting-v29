namespace StiVoting.Data;

/// <summary>The whole election database. Persisted to App_Data/election-db.json.</summary>
public class Db
{
    public int Version { get; set; }
    public Election Election { get; set; } = new();
    public List<Course> Courses { get; set; } = new();
    public List<Partylist> Partylists { get; set; } = new();
    public List<Position> Positions { get; set; } = new();
    public List<Candidate> Candidates { get; set; } = new();
    public List<Voter> Voters { get; set; } = new();
    /// <summary>Anonymous ballot entries. Never linked to a voter (ballot secrecy).</summary>
    public List<Vote> Votes { get; set; } = new();
    public List<Admin> Admins { get; set; } = new();
    /// <summary>
    /// Students who voted and were later deleted. Their ballot stays in the results (it can't be
    /// traced back), so if they are registered again they come back as "Voted" and can't vote twice.
    /// </summary>
    public List<RemovedVoter> RemovedVoted { get; set; } = new();
    /// <summary>
    /// The whole campus (council database only): every student who could vote, with their e-mail and
    /// their one voting code for every election. Each election's Voters list is picked from these by
    /// the election's conditions (see Roll), and records who voted in that election.
    /// </summary>
    public List<Voter> Students { get; set; } = new();
    public int NextId { get; set; } = 1000;
    public int NextTicket { get; set; } = 1;
    /// <summary>App settings (table AppSettings): theme colors, presentation options, banner…</summary>
    public Dictionary<string, string> Settings { get; set; } = new();
}

public class Election
{
    public string Name { get; set; } = "Student Council Election 2026";
    public string SchoolYear { get; set; } = "SY 2026–2027";
    public string Campus { get; set; } = "STI College";
    /// <summary>The first election day. Days has every one, in order; voting opens and closes at the same hours on each.</summary>
    public string Date { get; set; } = "2026-10-29";
    public List<string> Days { get; set; } = new();
    public string Opens { get; set; } = "08:00";
    public string Closes { get; set; } = "17:00";
    /// <summary>Draft → Scheduled → Open → Closed. Scheduled opens and closes by itself at the set times.</summary>
    public string Status { get; set; } = "Draft";
    /// <summary>Identifies this election in the history (ElectionHistory.ElectionRunId). New one after each reset.</summary>
    public string RunId { get; set; } = Guid.NewGuid().ToString();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAt { get; set; }
}

public class Course
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>"College" or "Basic Education". Each department has its own officers.</summary>
    public string Dept { get; set; } = Rules.College;
    /// <summary>Allowed levels: 1–4 for college, 7–10 for JHS, 11–12 for SHS.</summary>
    public List<int> Years { get; set; } = new() { 1, 2, 3, 4 };
}

public class Partylist
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Short { get; set; } = "";
    public string Color { get; set; } = "#0A5CA8";
    public string Motto { get; set; } = "";
    public string? Logo { get; set; }
}

public class Position
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Officer | Representative</summary>
    public string Type { get; set; } = "Officer";
    public int Order { get; set; }
    /// <summary>null = both departments</summary>
    public string? Dept { get; set; }
    /// <summary>null = all courses</summary>
    public string? Course { get; set; }
    /// <summary>null = all year levels</summary>
    public int? Year { get; set; }
    /// <summary>How many candidates win (and how many each voter may pick), e.g. 2 Peace Officers.</summary>
    public int Seats { get; set; } = 1;
}

public class Candidate
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int PositionId { get; set; }
    /// <summary>null = Independent</summary>
    public int? PartylistId { get; set; }
    public string Course { get; set; } = "";
    public int Year { get; set; }
    public string Section { get; set; } = "A";
    public string? Photo { get; set; }
    public string Platform { get; set; } = "";
}

public class Voter
{
    public string StudentNo { get; set; } = "";
    public string Name { get; set; } = "";
    public string Course { get; set; } = "";
    /// <summary>Department, copied from the course whenever the course is set.</summary>
    public string Dept { get; set; } = Rules.College;
    public int Year { get; set; }
    public string Section { get; set; } = "1";
    public string CodeHash { get; set; } = "";
    /// <summary>Voting code encrypted with ASP.NET Data Protection, so admins can display it.</summary>
    public string? CodeEnc { get; set; }
    public bool HasVoted { get; set; }
    public DateTime? VotedAt { get; set; }
    public string? Ticket { get; set; }
    /// <summary>Campus list only: the school e-mail the voting link is sent to.</summary>
    public string? Email { get; set; }
    /// <summary>Election voter lists only: when this election's voting link was last e-mailed.</summary>
    public DateTime? LinkSentAt { get; set; }
}

public class RemovedVoter
{
    public string StudentNo { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Ticket { get; set; }
    public DateTime? VotedAt { get; set; }
    public DateTime RemovedAt { get; set; }
}

public class Vote
{
    public int PositionId { get; set; }
    /// <summary>null = Abstain</summary>
    public int? CandidateId { get; set; }
}

public class Admin
{
    public const string NoPassword = "!";
    public string Username { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>PBKDF2 hash, or "!" for an invited account that has no password yet.</summary>
    public string PasswordHash { get; set; } = NoPassword;
    /// <summary>Lower-case e-mail address used to sign in and to reset the password.</summary>
    public string? Email { get; set; }
    /// <summary>Owner (can approve and manage admins) | Admin</summary>
    public string Role { get; set; } = "Admin";
    /// <summary>Invited | Pending | Active | Disabled</summary>
    public string Status { get; set; } = "Pending";
    public bool EmailVerified { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public bool IsOwner => Role == "Owner";
}

public static class Rules
{
    /// <summary>
    /// With votes sorted high to low: the candidate at <paramref name="i"/> wins if they have votes and beat
    /// the first candidate outside the winning places. Ties across that line win nobody (shown as Tied).
    /// </summary>
    public static bool Wins(IReadOnlyList<int> sortedVotes, int i, int seats) =>
        sortedVotes[i] > 0 && sortedVotes[i] > (seats < sortedVotes.Count ? sortedVotes[seats] : -1);

    /// <summary>
    /// Call when adding a voter. If this student already voted before being deleted,
    /// they are restored as Voted with their original ticket, so they can't vote again.
    /// </summary>
    public static bool RestorePriorVote(Db db, Voter v)
    {
        var prior = db.RemovedVoted.FirstOrDefault(r => r.StudentNo == v.StudentNo);
        if (prior == null) return false;
        v.HasVoted = true;
        v.Ticket = prior.Ticket;
        v.VotedAt = prior.VotedAt;
        db.RemovedVoted.Remove(prior);
        return true;
    }

    public const string College = "College";
    public const string BasicEd = "Basic Education";
    public static readonly string[] Depts = { College, BasicEd };

    /// <summary>College groups students by Block (A-101, A-201…); JHS/SHS by Section.</summary>
    public static string SectionWord(string? dept) => dept == College ? "Block" : "Section";

    /// <summary>Officer titles are prefixed so each department's officers are clearly separate.</summary>
    public static string OfficerPrefix(string? dept) => dept == College ? "College" : dept == BasicEd ? "High School" : "";

    /// <summary>
    /// College block = year + semester: 1st year 1st sem → "A-101", 2nd year → "A-201", 4th year 2nd sem → "A-402".
    /// Accepts "1" / "2" (the semester, as in level 1Y1), "101", "A101", "A-101", "Block A-101".
    /// JHS/SHS sections stay as given (blank → "1").
    /// </summary>
    public static string NormalizeSection(string? dept, int year, string? s)
    {
        s = (s ?? "").Trim().ToUpperInvariant();
        foreach (var pre in new[] { "BLOCK ", "SECTION ", "SEC " }) if (s.StartsWith(pre)) s = s[pre.Length..].Trim();
        if (dept != College) return s.Length == 0 ? "1" : s;

        if (s.Length == 0) return $"A-{year}01";
        if (s.Length == 1 && char.IsDigit(s[0])) return $"A-{year}0{s}";            // semester number
        if (s.Length == 1 && s[0] is >= 'A' and <= 'I') return $"A-{year}0{s[0] - 'A' + 1}"; // older "A"/"B" blocks
        var m = System.Text.RegularExpressions.Regex.Match(s, @"^([A-Z])?\s*-?\s*(\d{3})$");
        if (m.Success) return $"{(m.Groups[1].Success ? m.Groups[1].Value : "A")}-{m.Groups[2].Value}";
        return s;
    }

    /// <summary>"Block A-101" for college, "Section 1" for JHS/SHS.</summary>
    public static string SectionLabel(string? dept, string section) => $"{SectionWord(dept)} {section}";

    public static bool IsEligible(Position p, Voter v) =>
        (p.Dept == null || p.Dept == v.Dept) && (p.Course == null || p.Course == v.Course) && (p.Year == null || p.Year == v.Year);

    public static string Scope(Position p)
    {
        if (p.Course != null) return $"{p.Course} · {(p.Year == null ? "All levels" : YearLabel(p.Year.Value))}";
        var who = p.Dept == null ? "All students" : p.Dept == College ? "All college programs" : "All JHS & SHS";
        return p.Year == null ? who : $"{who} · {YearLabel(p.Year.Value)}";
    }

    /// <summary>1–4 → "1st Year"…; 7–12 → "Grade 7"….</summary>
    public static string YearLabel(int y) => y switch
    {
        1 => "1st Year", 2 => "2nd Year", 3 => "3rd Year", 4 => "4th Year",
        >= 5 => $"Grade {y}",
        _ => $"Year {y}",
    };

    public static Course CourseOf(Db db, string? code) =>
        db.Courses.FirstOrDefault(c => c.Code == code) ?? throw new ApiError(400, "Choose a valid program.");

    /// <summary>Checks the year/grade is allowed for the course and returns the course.</summary>
    public static Course CheckYear(Db db, string? course, int year)
    {
        var c = CourseOf(db, course);
        if (!c.Years.Contains(year))
            throw new ApiError(400, $"{c.Code} levels are {string.Join(", ", c.Years.Select(YearLabel))}.");
        return c;
    }

    /// <summary>
    /// Next free Voter ID for a department: College 02000100001…, Basic Education 02000200001….
    /// Starts with 02000 so it fits the sign-in box.
    /// </summary>
    public static string NextVoterId(Db db, string dept)
    {
        var prefix = dept == BasicEd ? "020002" : "020001";
        var taken = db.Students.Select(v => v.StudentNo).Concat(db.Voters.Select(v => v.StudentNo)).Concat(db.RemovedVoted.Select(r => r.StudentNo))
            .Where(n => n.StartsWith(prefix) && n.Length == 11)
            .Select(n => int.TryParse(n[6..], out var k) ? k : 0);
        int next = taken.DefaultIfEmpty(0).Max() + 1;
        if (next > 99999) throw new ApiError(400, "No more Voter IDs available for this department.");
        return prefix + next.ToString("00000");
    }
}

public class ApiError : Exception
{
    public int Status { get; }
    public ApiError(int status, string message) : base(message) => Status = status;
}
