namespace StiVoting.Data;

/// <summary>
/// Starting data, created the first time the app runs (when App_Data/election-db.json doesn't exist).
/// Students come from the class lists in the SeedData folder (.xls, .xlsx or .csv: NAME | PROGRAM | LEVEL).
/// No party-lists or candidates are created — add the real ones in Admin → Positions & candidates.
/// </summary>
public static class Seed
{
    /// <summary>Bump this to rebuild older databases (the old file is kept as a backup).</summary>
    public const int Version = 4;

    public const string DemoAdminUser = "admin";
    /// <summary>Hash of the first, random admin password, so the app can ask for it to be changed. The password itself is never saved.</summary>
    public const string FirstPasswordKey = "admin.firstPasswordHash";

    static readonly string[] Officers = { "President", "Vice President", "Secretary", "Treasurer", "Auditor", "Public Relations Officer" };

    /// <summary>
    /// Updates a version-2 or 3 database in place (keeps Voter IDs, codes, candidates and votes):
    /// college sections become blocks by year and semester (1Y1 → A-101, 4Y2 → A-402),
    /// and officer titles get their department prefix (College President, High School President…).
    /// </summary>
    public static void Upgrade(Db db)
    {
        foreach (var v in db.Voters) v.Section = Rules.NormalizeSection(v.Dept, v.Year, v.Section);
        foreach (var c in db.Candidates)
        {
            var dept = db.Courses.FirstOrDefault(x => x.Code == c.Course)?.Dept;
            c.Section = Rules.NormalizeSection(dept, c.Year, c.Section);
        }
        foreach (var p in db.Positions.Where(p => p.Type == "Officer" && p.Dept != null && Officers.Contains(p.Name)))
            p.Name = $"{Rules.OfficerPrefix(p.Dept)} {p.Name}";
        db.Version = Version;
    }

    public static Db Create(string seedDir)
    {
        var db = new Db { Version = Version, NextId = 100 };
        db.Election.Status = "Draft";
        var password = Passwords.NewCode() + "-" + Passwords.NewCode();
        var hash = Passwords.Hash(password);
        db.Admins.Add(new Admin { Username = DemoAdminUser, Name = "Election Administrator", PasswordHash = hash, Role = "Owner", Status = "Active" });
        db.Settings[FirstPasswordKey] = hash;
        Console.WriteLine($"[seed] FIRST ADMIN SIGN-IN  username: {DemoAdminUser}  password: {password}  (shown only now: write it down, sign in and change it)");
        db.Courses = Roster.DefaultCourses();

        // Positions: each department has its own officers, plus one representative per program.
        int order = 1;
        foreach (var dept in Rules.Depts)
        {
            foreach (var o in Officers)
                db.Positions.Add(new Position { Id = db.NextId++, Name = $"{Rules.OfficerPrefix(dept)} {o}", Type = "Officer", Dept = dept, Order = order++ });
            foreach (var c in db.Courses.Where(c => c.Dept == dept))
                db.Positions.Add(new Position { Id = db.NextId++, Name = $"{c.Code} Representative", Type = "Representative", Dept = dept, Course = c.Code, Order = order++ });
        }

        // Students from the class lists.
        var rows = new List<Roster.Row>();
        if (Directory.Exists(seedDir))
        {
            foreach (var file in Directory.GetFiles(seedDir).Where(f => f.EndsWith(".xls", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f))
            {
                try
                {
                    using var fs = File.OpenRead(file);
                    var (r, problems) = Roster.Parse(SheetReader.Read(fs, file), db.Courses);
                    rows.AddRange(r);
                    Console.WriteLine($"[seed] {Path.GetFileName(file)}: {r.Count} students{(problems.Count > 0 ? $", {problems.Count} rows skipped" : "")}");
                    foreach (var p in problems.Take(20)) Console.WriteLine($"[seed]   row {p.Line}: {p.Name} — {p.Message}");
                }
                catch (Exception e)
                {
                    Console.WriteLine($"[seed] {Path.GetFileName(file)}: couldn't read ({e.Message})");
                }
            }
        }

        // Voter IDs in a tidy order: department, program (as listed), level, section, name.
        var courseOrder = db.Courses.Select((c, i) => (c.Code, i)).ToDictionary(x => x.Code, x => x.i);
        var seen = new HashSet<string>();
        foreach (var r in rows.OrderBy(r => courseOrder[r.Course]).ThenBy(r => r.Year).ThenBy(r => r.Section).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (!seen.Add(r.NameKey)) continue; // same student in two files
            db.Students.Add(new Voter
            {
                StudentNo = r.StudentNo ?? Rules.NextVoterId(db, r.Dept),
                Name = r.Name, Course = r.Course, Dept = r.Dept, Year = r.Year, Section = r.Section, Email = r.Email ?? Roll.SchoolEmail(r.Name, r.StudentNo ?? ""),
                // Codes are generated at startup (CodeVault.EnsureCodes), so the admin can view them.
            });
        }
        foreach (var s in db.Students.Where(s => string.IsNullOrEmpty(s.Email))) s.Email = Roll.SchoolEmail(s.Name, s.StudentNo);
        Console.WriteLine($"[seed] Registered {db.Students.Count} students. Each election picks its voters from them.");
        return db;
    }
}
