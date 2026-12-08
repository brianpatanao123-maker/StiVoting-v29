using StiVoting.Data;

namespace StiVoting.Api;

/// <summary>
/// Import voters from Excel (.xlsx / .xls) or CSV — for example the registrar's class lists
/// (NAME | PROGRAM | LEVEL). A Voter ID column is optional: students without one get a new Voter ID.
/// POST /api/admin/voters/import?dryRun=true  → checks the file and returns a preview (nothing saved)
/// POST /api/admin/voters/import?dryRun=false → saves the valid rows
/// Option update=true also updates details of students already registered who haven't voted.
/// Students already registered are recognized by Voter ID, or by name + program when there's no ID.
/// </summary>
public static class ImportApi
{
    public static void MapImportApi(this WebApplication app)
    {
        app.MapPost("/api/admin/voters/import", async (HttpRequest req, Council store, Elections all, CodeVault vault, bool? dryRun, bool? update) =>
        {
            var form = await req.ReadFormAsync();
            var file = form.Files.FirstOrDefault() ?? throw new ApiError(400, "Choose an Excel or CSV file to import.");
            if (file.Length > 10 * 1024 * 1024) throw new ApiError(400, "The file is larger than 10 MB.");

            List<List<string>> sheet;
            using (var ms = new MemoryStream())
            {
                await file.CopyToAsync(ms);
                ms.Position = 0;
                sheet = SheetReader.Read(ms, file.FileName);
            }

            var courses = store.Read(db => db.Courses.ToList());
            var (rows, problems) = Roster.Parse(sheet, courses);
            int totalRows = rows.Count + problems.Count;

            // Compare against the register.
            var (byId, byName) = store.Read(db => (
                db.Students.ToDictionary(v => v.StudentNo, v => false),
                db.Students.GroupBy(v => Roster.Key(v.Name, v.Course)).ToDictionary(g => g.Key, g => (g.First().StudentNo, HasVoted: false))));
            var toAdd = new List<Roster.Row>();
            var toUpdate = new List<(Roster.Row row, string id)>();
            int unchanged = 0;
            foreach (var r in rows)
            {
                string? id = null; bool voted = false;
                if (r.StudentNo != null) { if (byId.TryGetValue(r.StudentNo, out voted)) id = r.StudentNo; }
                else if (byName.TryGetValue(r.NameKey, out var hit)) { id = hit.StudentNo; voted = hit.HasVoted; }

                if (id == null) { toAdd.Add(r); continue; }
                if (update == true && !voted) toUpdate.Add((r, id));
                else if (update == true && voted) problems.Add(new(r.Line, id, r.Name, "Already voted — details can't be changed."));
                else unchanged++;
            }

            if (dryRun != false)
            {
                return Results.Ok(new
                {
                    fileName = file.FileName,
                    totalRows,
                    add = toAdd.Count, update = toUpdate.Count, skipped = unchanged,
                    newIds = toAdd.Count(r => r.StudentNo == null),
                    errors = problems.OrderBy(p => p.Line),
                    preview = toAdd.Select(r => (r, id: r.StudentNo, action: "Add"))
                        .Concat(toUpdate.Select(u => (r: u.row, id: (string?)u.id, action: "Update")))
                        .OrderBy(x => x.r.Line).Take(200).Select(x => new
                        {
                            x.r.Line, studentNo = x.id, x.r.Name, x.r.Course, x.r.Dept, x.r.Year, x.r.Section, x.action,
                            hasCode = !string.IsNullOrEmpty(x.r.Code)
                        })
                });
            }

            // Hash codes before taking the lock (hashing is the slow part).
            var prepared = toAdd.Select(r =>
            {
                var code = string.IsNullOrEmpty(r.Code) ? Passwords.NewCode() : r.Code;
                return (row: r, hash: Passwords.Hash(code, 10_000), enc: vault.Protect(code));
            }).ToList();
            var updCodes = update == true
                ? toUpdate.Where(u => !string.IsNullOrEmpty(u.row.Code)).ToDictionary(u => u.id, u => (hash: Passwords.Hash(u.row.Code!, 10_000), enc: vault.Protect(u.row.Code!)))
                : new();

            var result = store.Write(db =>
            {
                int added = 0, updated = 0;
                var ids = db.Students.ToDictionary(v => v.StudentNo);
                var names = db.Students.GroupBy(v => Roster.Key(v.Name, v.Course)).ToDictionary(g => g.Key, g => g.First());
                foreach (var (r, hash, enc) in prepared)
                {
                    if (r.StudentNo != null ? ids.ContainsKey(r.StudentNo) : names.ContainsKey(r.NameKey)) continue; // registered meanwhile
                    var v = new Voter
                    {
                        StudentNo = r.StudentNo ?? Rules.NextVoterId(db, r.Dept),
                        Name = r.Name, Course = r.Course, Dept = r.Dept, Year = r.Year, Section = r.Section, CodeHash = hash, CodeEnc = enc
                    };
                    v.Email = r.Email ?? Roll.SchoolEmail(v.Name, v.StudentNo);
                    db.Students.Add(v);
                    ids[v.StudentNo] = v; names[r.NameKey] = v;
                    added++;
                }
                foreach (var (r, id) in toUpdate)
                {
                    if (!ids.TryGetValue(id, out var v)) continue;
                    v.Name = r.Name; v.Course = r.Course; v.Dept = r.Dept; v.Year = r.Year; v.Section = r.Section;
                    if (r.Email != null) v.Email = r.Email;
                    if (updCodes.TryGetValue(id, out var c)) { v.CodeHash = c.hash; v.CodeEnc = c.enc; }
                    updated++;
                }
                return new { added, updated };
            });
            all.SyncAll();   // new students join the elections whose conditions they fit

            return Results.Ok(new { result.added, result.updated, skipped = unchanged, errors = problems.Count });
        }).RequireAuthorization("admin");
    }
}
