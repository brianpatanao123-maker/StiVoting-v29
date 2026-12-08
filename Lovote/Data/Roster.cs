using System.Text.RegularExpressions;

namespace StiVoting.Data;

/// <summary>
/// Programs offered and the rules for reading class lists (used by the starting data and by Excel import).
/// Class lists can look like the registrar's: NAME | PROGRAM | LEVEL with LEVEL such as "1Y1" (1st year,
/// section 1) or "12" (Grade 12). A Voter ID / student number column is optional.
/// </summary>
public static class Roster
{
    static readonly List<int> CollegeYears = new() { 1, 2, 3, 4 };
    static readonly List<int> JhsYears = new() { 7, 8, 9, 10 };
    static readonly List<int> ShsYears = new() { 11, 12 };

    public static List<Course> DefaultCourses() => new()
    {
        new() { Code = "BSIT", Name = "BS Information Technology", Dept = Rules.College, Years = CollegeYears.ToList() },
        new() { Code = "BSCpE", Name = "BS Computer Engineering", Dept = Rules.College, Years = CollegeYears.ToList() },
        new() { Code = "BSBAOM", Name = "BS Business Administration – Operations Management", Dept = Rules.College, Years = CollegeYears.ToList() },
        new() { Code = "BSAIS", Name = "BS Accounting Information System", Dept = Rules.College, Years = CollegeYears.ToList() },
        new() { Code = "BSHM", Name = "BS Hospitality Management", Dept = Rules.College, Years = CollegeYears.ToList() },
        new() { Code = "BSTM", Name = "BS Tourism Management", Dept = Rules.College, Years = CollegeYears.ToList() },
        new() { Code = "JHS", Name = "Junior High School", Dept = Rules.BasicEd, Years = JhsYears.ToList() },
        new() { Code = "STEM", Name = "SHS – Science, Technology, Engineering and Mathematics", Dept = Rules.BasicEd, Years = ShsYears.ToList() },
        new() { Code = "ABM", Name = "SHS – Accountancy, Business and Management", Dept = Rules.BasicEd, Years = ShsYears.ToList() },
        new() { Code = "HUMSS", Name = "SHS – Humanities and Social Sciences", Dept = Rules.BasicEd, Years = ShsYears.ToList() },
        new() { Code = "ASSH", Name = "SHS – Arts, Social Sciences and Humanities", Dept = Rules.BasicEd, Years = ShsYears.ToList() },
        new() { Code = "BE", Name = "SHS – Business and Entrepreneurship", Dept = Rules.BasicEd, Years = ShsYears.ToList() },
        new() { Code = "ICT", Name = "SHS – Information and Communications Technology", Dept = Rules.BasicEd, Years = ShsYears.ToList() },
        new() { Code = "MAWD", Name = "SHS – Mobile App and Web Development", Dept = Rules.BasicEd, Years = ShsYears.ToList() },
    };

    public record Row(int Line, string? StudentNo, string Name, string Course, string Dept, int Year, string Section, string? Code, string? Email = null)
    {
        /// <summary>Identifies a student when the file has no Voter ID: name + program.</summary>
        public string NameKey => Key(Name, Course);
    }
    public record Problem(int Line, string StudentNo, string Name, string Message);

    public static string Key(string name, string course) => Squash(name) + "|" + course.ToUpperInvariant();

    public const int MaxRows = 10_000;

    public static (List<Row> rows, List<Problem> problems) Parse(List<List<string>> sheet, List<Course> courses)
    {
        var problems = new List<Problem>();
        int headerIdx = -1;
        Dictionary<string, int> col = new();
        for (int i = 0; i < Math.Min(10, sheet.Count) && headerIdx < 0; i++)
        {
            var map = MapHeaders(sheet[i]);
            bool hasName = map.ContainsKey("name") || (map.ContainsKey("first") && map.ContainsKey("last"));
            if (hasName && map.ContainsKey("course")) { headerIdx = i; col = map; }
        }
        if (headerIdx < 0)
            throw new ApiError(400, "Couldn't find the header row. The file needs columns like: Name, Program, Level (and optionally Voter ID, Section, Voting Code). Download the template to see the format.");
        if (!col.ContainsKey("year")) throw new ApiError(400, "Missing a Level / Year Level column.");

        string Cell(List<string> r, string key) => col.TryGetValue(key, out var i) && i < r.Count ? r[i].Trim() : "";

        var rows = new List<Row>();
        var seenId = new Dictionary<string, int>();
        var seenName = new Dictionary<string, int>();
        for (int i = headerIdx + 1; i < sheet.Count; i++)
        {
            var r = sheet[i];
            int line = i + 1;
            if (r.All(string.IsNullOrWhiteSpace)) continue;
            if (rows.Count + problems.Count >= MaxRows) { problems.Add(new(line, "", "", $"Stopped at {MaxRows:N0} rows. Split the file and import the rest separately.")); break; }

            var sn = Cell(r, "sn").Replace(" ", "").Replace("-", "");
            if (sn.StartsWith('=')) sn = sn.TrimStart('=').Trim('"'); // ="02000..." from the CSV export
            var name = Cell(r, "name");
            if (name.Length == 0) name = $"{Cell(r, "last")}, {Cell(r, "first")}".Trim(' ', ',');
            name = CleanName(name);

            if (sn.Length > 0)
            {
                if (Regex.IsMatch(sn, @"^\d{1,11}$")) sn = sn.PadLeft(11, '0'); // Excel drops leading zeroes
                if (!Regex.IsMatch(sn, @"^\d{11}$")) { problems.Add(new(line, sn, name, "Voter ID / student number must be 11 digits (or leave it blank).")); continue; }
            }
            if (name.Length == 0) { problems.Add(new(line, sn, name, "Name is empty.")); continue; }

            var courseIn = Cell(r, "course");
            var course = MatchCourse(courses, courseIn);
            if (course == null) { problems.Add(new(line, sn, name, $"Unknown program \"{courseIn}\". Use one of: {string.Join(", ", courses.Select(c => c.Code))}.")); continue; }

            var levelIn = Cell(r, "year");
            var (year, sectionFromLevel) = ParseLevel(levelIn);
            if (year == 0 || !course.Years.Contains(year))
            {
                problems.Add(new(line, sn, name, $"Level \"{levelIn}\" isn't valid for {course.Code} ({string.Join(", ", course.Years.Select(Rules.YearLabel))})."));
                continue;
            }

            var sectionIn = Cell(r, "section");
            var section = Rules.NormalizeSection(course.Dept, year, sectionIn.Length > 0 ? sectionIn : sectionFromLevel);
            if (section.Length > 8) { problems.Add(new(line, sn, name, $"{Rules.SectionWord(course.Dept)} \"{section}\" is too long (max 8 characters).")); continue; }

            var code = Cell(r, "code").ToUpperInvariant();
            if (code.Length is > 0 and < 6) { problems.Add(new(line, sn, name, "Voting code must be at least 6 characters (or leave it blank to generate one).")); continue; }

            var email = Cell(r, "email").ToLowerInvariant();
            if (email.Length > 0 && (email.Length > 254 || !Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[a-z]{2,}$"))) { problems.Add(new(line, sn, name, $"E-mail \"{email}\" isn't valid (or leave it blank to make one from the name and number).")); continue; }
            var row = new Row(line, sn.Length > 0 ? sn : null, name, course.Code, course.Dept, year, section, code.Length > 0 ? code : null, email.Length > 0 ? email : null);
            if (row.StudentNo != null && seenId.TryGetValue(row.StudentNo, out var dupId)) { problems.Add(new(line, sn, name, $"Same Voter ID as row {dupId} in this file.")); continue; }
            if (seenName.TryGetValue(row.NameKey, out var dupName)) { problems.Add(new(line, sn, name, $"Same name and program as row {dupName} in this file.")); continue; }
            if (row.StudentNo != null) seenId[row.StudentNo] = line;
            seenName[row.NameKey] = line;
            rows.Add(row);
        }
        return (rows, problems);
    }

    /// <summary>"1Y1" → (1, "1"); "4Y2" → (4, "2") — the second number is the semester; for college these become Block A-101 / A-402; "12" / "Grade 12" → (12, null); "2nd Year" → (2, null).</summary>
    public static (int year, string? section) ParseLevel(string s)
    {
        s = s.Trim();
        var m = Regex.Match(s, @"^(\d{1,2})\s*[Yy]\s*(\w{1,4})$");
        if (m.Success) return (int.Parse(m.Groups[1].Value), m.Groups[2].Value.ToUpperInvariant());
        var n = Regex.Match(s, @"\d{1,2}");
        if (n.Success) return (int.Parse(n.Value), null);
        return (Squash(s) switch
        {
            var x when x.StartsWith("first") => 1,
            var x when x.StartsWith("second") => 2,
            var x when x.StartsWith("third") => 3,
            var x when x.StartsWith("fourth") => 4,
            _ => 0,
        }, null);
    }

    /// <summary>"AMARANTO,KISHARA LEXA " → "AMARANTO, KISHARA LEXA".</summary>
    public static string CleanName(string name)
    {
        name = Regex.Replace(name, @"\s+", " ").Trim();
        name = Regex.Replace(name, @"\s*,\s*", ", ");
        return name.Trim(' ', ',');
    }

    public static Course? MatchCourse(List<Course> courses, string input)
    {
        var q = Squash(input);
        if (q.Length == 0) return null;
        return courses.FirstOrDefault(c => Squash(c.Code) == q)
            ?? courses.FirstOrDefault(c => Squash(c.Name) == q)
            ?? q switch
            {
                "bsba" or "bsbaom" or "bsoperationsmanagement" => courses.FirstOrDefault(c => c.Code == "BSBAOM"),
                "juniorhigh" or "juniorhighschool" or "grade7" or "grade8" or "grade9" or "grade10" => courses.FirstOrDefault(c => c.Code == "JHS"),
                "humms" => courses.FirstOrDefault(c => c.Code == "HUMSS"),
                _ => null,
            };
    }

    static Dictionary<string, int> MapHeaders(List<string> header)
    {
        var map = new Dictionary<string, int>();
        for (int i = 0; i < header.Count; i++)
        {
            string? key = Squash(header[i]) switch
            {
                "voterid" or "voterno" or "voternumber" or "studentnumber" or "studentno" or "studentnum" or "studentid" or "usernumber" or "userno" or "idnumber" or "idno" or "snumber" or "sn" => "sn",
                "name" or "fullname" or "studentname" or "completename" or "names" => "name",
                "firstname" or "givenname" => "first",
                "lastname" or "surname" or "familyname" => "last",
                "course" or "program" or "programcode" or "coursecode" or "strand" or "courseprogram" => "course",
                "year" or "yearlevel" or "yr" or "level" or "yrlevel" or "grade" or "gradelevel" or "yearsection" or "yrsec" => "year",
                "section" or "block" or "sec" or "class" or "blocksection" or "sectionblock" => "section",
                "votingcode" or "code" or "password" or "votingpassword" or "electioncode" => "code",
                "email" or "emailaddress" or "schoolemail" or "studentemail" or "outlook" or "mail" or "outlookemail" => "email",
                _ => null,
            };
            if (key != null && !map.ContainsKey(key)) map[key] = i;
        }
        return map;
    }

    public static string Squash(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]", "");
}
