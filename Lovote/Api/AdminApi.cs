using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using StiVoting.Data;

namespace StiVoting.Api;

public record AdminLoginReq(string? Username, string? Password);
public record StatusReq(string Status);
public record PasswordReq(string? Current, string? New);
public record ElectionReq(string? Name, string? SchoolYear, string? Campus, string[]? Days, string? Opens, string? Closes);
public record VoterReq(string? StudentNo, string? Name, string? Course, int Year, string? Section, string? Code, string? Email);
public record PositionReq(string? Name, string? Type, string? Dept, string? Course, int? Year, int? Order, int? Seats);
public record PartylistReq(string? Name, string? Short, string? Color, string? Motto);
public record ResetReq(string? Password, string? Confirm, bool KeepVoters);
public record CandidateReq(string? Name, int PositionId, int? PartylistId, string? Course, int Year, string? Section, string? Platform);

public static class AdminApi
{
    public static void MapAdminApi(this WebApplication app)
    {
        var g = app.MapGroup("/api/admin").RequireAuthorization("admin");

        g.MapGet("/me", (Organization org, Elections all, Council council, ClaimsPrincipal user) =>
        {
            org.Schedule.Tick();
            var election = org.Store.Read(db => db.Election);
            var elections = all.All.Select(o => o.Store.Read(db => new { o.Id, o.Name, election = new { db.Election.Name, db.Election.Status } })).ToList();
            return council.Read(db =>
            {
                var a = AuthApi.Me(db, user);
                return new
                {
                    a.Username, a.Name, a.Email, a.EmailVerified, a.Role, isOwner = a.IsOwner, photo = ProfileApi.Get(db, a.Username).Photo,
                    org = new { org.Id, org.Name },
                    elections = elections.Where(o => a.IsOwner || o.Id == 0).ToList(),   // only Head Admins can open the others
                    election, usingDefaultPassword = db.Settings.GetValueOrDefault(Seed.FirstPasswordKey) == a.PasswordHash,
                    pendingAdmins = a.IsOwner ? db.Admins.Count(x => x.Status == "Pending" && x.EmailVerified) : 0,
                    adminIdleMinutes = SettingsApi.Get(db, AppConfig.SecurityKey, AppConfig.DefaultSecurity).AdminIdleMinutes,
                };
            });
        });

        // ---------------- Results export ----------------
        g.MapGet("/results.csv", (Store s) =>
        {
            var (title, rows) = s.Read(db =>
            {
                var snap = History.Take(db);
                return ($"{db.Election.Name} - {db.Election.SchoolYear} - status: {db.Election.Status} - exported {DateTime.Now:yyyy-MM-dd HH:mm}", snap.Results);
            });
            var csv = History.ResultsCsv(title, rows);
            return Results.File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray(), "text/csv", "election-results.csv");
        });

        // ---------------- Reset for the next election ----------------
        // Permanently deletes this election's votes, candidates and party-lists, and clears who voted.
        // Keeps: admin accounts, programs, positions, the election details and who can vote.
        g.MapPost("/reset", (ResetReq req, Store s, Council council, Organization org, Elections all, Schedule sched, ClaimsPrincipal user, IWebHostEnvironment env) =>
        {
            if (req.Confirm != "RESET") throw new ApiError(400, "Type RESET to confirm.");
            if (!Passwords.Verify(req.Password ?? "", council.Read(db => AuthApi.Me(db, user).PasswordHash))) throw new ApiError(400, "Admin password is incorrect.");
            var hadBallots = s.Read(db =>
            {
                if (db.Election.Status is "Open" or "Scheduled") throw new ApiError(423, "Voting is open or scheduled. Close voting or go back to draft before resetting.");
                return db.Votes.Count > 0 || db.NextTicket > 1;
            });
            // Keep this election in the history first. If that can't be saved, nothing is deleted.
            if (hadBallots && !sched.ArchiveIfNeeded(user.Identity!.Name!, evenIfNotClosed: true))
                throw new ApiError(503, "The results couldn't be saved to the election history, so nothing was deleted. Check SQL Server and try again.");

            var photos = new List<string>();
            var result = s.Write(db =>
            {
                if (db.Election.Status is "Open" or "Scheduled") throw new ApiError(423, "Voting is open or scheduled. Close voting or go back to draft before resetting.");
                int votes = db.Voters.Count(v => v.HasVoted), cands = db.Candidates.Count, parties = db.Partylists.Count;
                photos.AddRange(db.Candidates.Select(c => c.Photo).Concat(db.Partylists.Select(p => p.Logo)).Where(p => !string.IsNullOrEmpty(p))!);
                db.Votes.Clear();
                db.Candidates.Clear();
                db.Partylists.Clear();
                db.RemovedVoted.Clear();
                // Voters stay chosen by the election's conditions; only who voted and who got a link is cleared.
                foreach (var v in db.Voters) { v.HasVoted = false; v.VotedAt = null; v.Ticket = null; v.LinkSentAt = null; }
                db.NextTicket = 1;
                db.Election.Status = "Draft";
                db.Election.RunId = Guid.NewGuid().ToString();   // a new election; the old one stays in the history
                db.Election.CreatedAt = DateTime.UtcNow;
                db.Election.ClosedAt = null;
                return new { ok = true, ballotsCleared = votes, candidatesDeleted = cands, partylistsDeleted = parties, votersKept = db.Voters.Count };
            });
            all.Sync(org);   // students who had voted but no longer fit the conditions leave the list now
            // Database is committed; now remove the old candidate photos from disk.
            foreach (var url in photos) Uploads.Delete(url, env.WebRootPath);
            Console.WriteLine($"[reset] Election data reset by {user.Identity!.Name} at {DateTime.Now:yyyy-MM-dd HH:mm}.");
            return Results.Ok(result);
        });

        // ---------------- Overview ----------------
        g.MapGet("/overview", (Store s) => s.Read(db =>
        {
            int eligible = db.Voters.Count, voted = db.Voters.Count(v => v.HasVoted);
            var byCourse = db.Courses.Select(c =>
            {
                var vs = db.Voters.Where(v => v.Course == c.Code).ToList();
                return new
                {
                    c.Code, c.Name, c.Dept, eligible = vs.Count, voted = vs.Count(v => v.HasVoted),
                    years = c.Years.Select(y => new { year = y, eligible = vs.Count(v => v.Year == y), voted = vs.Count(v => v.Year == y && v.HasVoted) })
                };
            });
            var byYear = db.Courses.SelectMany(c => c.Years.Select(y => (c.Dept, y))).Distinct().OrderBy(x => x.y).Select(x => new
            {
                year = x.y, label = Rules.YearLabel(x.y), dept = x.Dept,
                eligible = db.Voters.Count(v => v.Year == x.y && v.Dept == x.Dept), voted = db.Voters.Count(v => v.Year == x.y && v.Dept == x.Dept && v.HasVoted)
            });
            var byDept = Rules.Depts.Select(d => new
            {
                dept = d, eligible = db.Voters.Count(v => v.Dept == d), voted = db.Voters.Count(v => v.Dept == d && v.HasVoted)
            });
            var tally = db.Votes.GroupBy(v => (v.PositionId, v.CandidateId)).ToDictionary(x => x.Key, x => x.Count());
            var results = db.Positions.OrderBy(p => p.Order).Select(p =>
            {
                var cands = db.Candidates.Where(c => c.PositionId == p.Id).Select(c => new
                {
                    c.Id, c.Name, c.PartylistId, c.Photo, c.Course, c.Year,
                    votes = tally.GetValueOrDefault((p.Id, c.Id))
                }).OrderByDescending(c => c.votes).ToList();
                int abstain = tally.GetValueOrDefault((p.Id, (int?)null));
                var votes = cands.Select(c => c.votes).ToList();
                return new
                {
                    p.Id, p.Name, p.Type, p.Dept, p.Seats, scope = Rules.Scope(p),
                    eligible = db.Voters.Count(v => Rules.IsEligible(p, v)),
                    // Ballots for this position. With several winners a ballot can hold more than one vote, so count voters instead.
                    total = p.Seats == 1 ? cands.Sum(c => c.votes) + abstain : db.Voters.Count(v => v.HasVoted && Rules.IsEligible(p, v)),
                    abstain, candidates = cands,
                    winners = cands.Where((c, i) => Rules.Wins(votes, i, p.Seats)).Select(c => c.Id).ToList()
                };
            }).ToList();
            var partylists = db.Partylists.Select(pl => new
            {
                pl.Id, pl.Name, pl.Short, pl.Color, pl.Logo,
                candidates = db.Candidates.Count(c => c.PartylistId == pl.Id),
                leading = results.Sum(r => r.candidates.Count(c => r.winners.Contains(c.Id) && c.PartylistId == pl.Id)),
                votes = db.Votes.Count(v => v.CandidateId != null && db.Candidates.Any(c => c.Id == v.CandidateId && c.PartylistId == pl.Id))
            });
            return new { election = db.Election, eligible, voted, byCourse, byYear, byDept, results, partylists, updated = DateTime.UtcNow };
        }));

        // Election management: Draft → Scheduled (opens and closes by itself) → Open → Closed.
        // There is no "open now" or "reopen": voting follows the schedule, and an admin can only end it early.
        g.MapPost("/election/schedule", (Store s, Schedule sched) =>
        {
            var e = s.Write(db =>
            {
                if (db.Election.Status is "Open" or "Scheduled") throw new ApiError(400, "Voting is already open or scheduled.");
                CheckBallotReady(db);
                var (_, closes) = Schedule.Window(db.Election);
                if (closes <= DateTime.Now) throw new ApiError(400, "The closing time has already passed. Set a future election day or closing time first.");
                db.Election.Status = "Scheduled";
                return db.Election;
            });
            sched.Tick();
            return s.Read(db => db.Election);
        });
        g.MapPost("/election/unschedule", (Store s) => s.Write(db =>
        {
            if (db.Election.Status != "Scheduled") throw new ApiError(400, "Only a scheduled election can go back to draft.");
            // Between two election days: ballots were already cast, so it goes to Closed instead.
            db.Election.Status = db.Votes.Count > 0 ? "Closed" : "Draft";
            return db.Election;
        }));
        g.MapPost("/election/open", (Store s, Schedule sched, ClaimsPrincipal user) =>
        {
            s.Read(db => { if (db.Election.Status == "Open") throw new ApiError(400, "Voting is already open."); CheckBallotReady(db); return 0; });
            sched.Open(user.Identity!.Name!);
            return s.Read(db => db.Election);
        });
        g.MapPost("/election/close", (Store s, Schedule sched, ClaimsPrincipal user) =>
        {
            if (s.Read(db => db.Election.Status) != "Open") throw new ApiError(400, "Voting isn't open.");
            sched.Close(user.Identity!.Name!);
            return s.Read(db => db.Election);
        });

        g.MapPut("/election", (ElectionReq req, Store s) =>
        {
            var name = Check.Text(req.Name, "Election name", 200);
            var sy = Check.Text(req.SchoolYear, "School year", 50);
            var campus = Check.Text(req.Campus, "Campus", 100);
            var days = Check.Days(req.Days);
            var opens = Check.Time(req.Opens, "Voting opens");
            var closes = Check.Time(req.Closes, "Voting closes");
            if (string.CompareOrdinal(closes, opens) <= 0) throw new ApiError(400, "Voting must close after it opens.");
            return s.Write(db =>
            {
                var e = db.Election;
                if (e.Status == "Open" && (!days.SequenceEqual(e.Days) || opens != e.Opens))
                    throw new ApiError(423, "Voting is open, so only the closing time can change.");
                if (e.Status == "Open")
                {
                    var newClose = Schedule.Window(new Election { Days = days, Opens = opens, Closes = closes }).closes;
                    if (newClose <= DateTime.Now) throw new ApiError(400, "Pick a closing time later than now, or use End voting now.");
                }
                e.Name = name; e.SchoolYear = sy; e.Campus = campus; Schedule.SetDays(db, days); e.Opens = opens; e.Closes = closes;
                return e;
            });
        });

        // ---------------- Student Voters: the whole campus ----------------
        // Every student who could vote, with their e-mail and one voting code for every election.
        // "Voted" is shown for the election that is open in the admin (its own voter list).
        g.MapGet("/voters", (Council c, Store s, CodeVault vault, string? dept, string? course, int? year, string? section, string? status, string? q, int? page, int? size, bool? showCodes) =>
        {
            var roll = RollOf(s);
            return c.Read(db =>
            {
                var all = db.Students.Select(st => View(st, roll)).ToList();
                var list = Filter(all, dept, course, year, section, status, q, roll).ToList();
                int sz = Math.Clamp(size ?? 25, 5, 200), pg = Math.Max(1, page ?? 1);
                var matrix = db.Courses.Select(co => new
                {
                    co.Code, co.Name, co.Dept,
                    years = co.Years.Select(y =>
                    {
                        var vs = all.Where(v => v.Course == co.Code && v.Year == y).ToList();
                        return new { year = y, eligible = vs.Count, voted = vs.Count(v => v.HasVoted) };
                    })
                });
                return new
                {
                    total = list.Count, voted = list.Count(v => v.HasVoted), inElection = list.Count(v => roll.ContainsKey(v.StudentNo)), page = pg, size = sz,
                    items = list.Skip((pg - 1) * sz).Take(sz).Select(v => new { v.StudentNo, v.Name, v.Course, v.Dept, v.Year, v.Section, v.Email, v.HasVoted, v.VotedAt, v.Ticket, inElection = roll.ContainsKey(v.StudentNo), code = showCodes == true ? vault.Reveal(v.CodeEnc) : null }),
                    courses = db.Courses, matrix, depts = Rules.Depts,
                    sections = Filter(all, dept, course, year, null, null, null, roll).Select(v => v.Section).Distinct().OrderBy(x => x.Length).ThenBy(x => x)
                };
            });
        });

        g.MapGet("/voters/export.csv", (Council c, Store s, CodeVault vault, string? dept, string? course, int? year, string? section, string? status, string? q, bool? codes) =>
        {
            var roll = RollOf(s);
            var csv = c.Read(db =>
            {
                var sb = new StringBuilder("Voter ID,Name,E-mail,Department,Program,Level,Block/Section,In this election,Status,Ticket" + (codes == true ? ",Voting Code" : "") + "\r\n");
                foreach (var v in Filter(db.Students.Select(st => View(st, roll)), dept, course, year, section, status, q, roll))
                    sb.Append($"=\"{v.StudentNo}\",{Csv(v.Name)},{Csv(v.Email ?? "")},{v.Dept},{v.Course},{Rules.YearLabel(v.Year)},{Rules.SectionWord(v.Dept)} {v.Section},{(roll.ContainsKey(v.StudentNo) ? "Yes" : "No")},{(v.HasVoted ? "Voted" : "Not voted")},{v.Ticket}{(codes == true ? "," + vault.Reveal(v.CodeEnc) : "")}\r\n");
                return sb.ToString();
            });
            return Results.File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray(), "text/csv", "student-voters.csv");
        });

        g.MapPost("/voters", (VoterReq req, Council c, Elections all, CodeVault vault) =>
        {
            var sn = Roll.VoterId(req.StudentNo ?? "");
            var code = string.IsNullOrWhiteSpace(req.Code) ? Passwords.NewCode() : req.Code.Trim().ToUpperInvariant();
            if (sn.Length > 0 && !Regex.IsMatch(sn, @"^\d{11}$")) throw new ApiError(400, "Voter ID must be 11 digits (or the 6-digit LRN), or leave it blank to generate one.");
            if (code.Length < 6) throw new ApiError(400, "Voting code must be at least 6 characters.");
            var email = EmailOf(req.Email);
            var hash = Passwords.Hash(code);
            sn = c.Write(db =>
            {
                var course = ValidateVoter(db, req);
                if (sn.Length == 0) sn = Rules.NextVoterId(db, course.Dept);
                if (db.Students.Any(v => v.StudentNo == sn)) throw new ApiError(409, "That Voter ID is already registered.");
                var name = req.Name!.Trim();
                db.Students.Add(new Voter { StudentNo = sn, Name = name, Course = course.Code, Dept = course.Dept, Year = req.Year, Section = Rules.NormalizeSection(course.Dept, req.Year, req.Section), Email = email ?? Roll.SchoolEmail(name, sn), CodeHash = hash, CodeEnc = vault.Protect(code) });
                return sn;
            });
            all.SyncAll();
            return Results.Ok(new { code, studentNo = sn });
        });

        g.MapPut("/voters/{sn}", (string sn, VoterReq req, Council c, Elections all) =>
        {
            var email = EmailOf(req.Email);
            c.Write(db =>
            {
                var course = ValidateVoter(db, req);
                var v = db.Students.FirstOrDefault(x => x.StudentNo == sn) ?? throw new ApiError(404, "Student not found.");
                v.Name = req.Name!.Trim(); v.Course = course.Code; v.Dept = course.Dept; v.Year = req.Year; v.Section = Rules.NormalizeSection(course.Dept, req.Year, req.Section);
                v.Email = email ?? Roll.SchoolEmail(v.Name, v.StudentNo);   // blank: made from the name and number again
                return 0;
            });
            all.SyncAll();   // an election's voters follow changes to program, level or section
            return Results.Ok(new { ok = true });
        });

        g.MapPost("/voters/{sn}/reset-code", (string sn, Council c, CodeVault vault) =>
        {
            var code = Passwords.NewCode();
            var hash = Passwords.Hash(code);
            c.Write(db =>
            {
                var v = db.Students.FirstOrDefault(x => x.StudentNo == sn) ?? throw new ApiError(404, "Student not found.");
                v.CodeHash = hash;
                v.CodeEnc = vault.Protect(code);
                return 0;
            });
            return Results.Ok(new { code });
        });

        g.MapDelete("/voters/{sn}", (string sn, Council c, Elections all) =>
        {
            c.Write(db => { if (db.Students.RemoveAll(x => x.StudentNo == sn) == 0) throw new ApiError(404, "Student not found."); return 0; });
            all.SyncAll();   // leaves every election where they haven't voted; a ballot already cast stays counted
            return Results.Ok(new { ok = true });
        });

        // ---------------- Ballot configuration ----------------
        g.MapGet("/config", (Store s) => s.Read(db => new
        {
            election = db.Election, courses = db.Courses, partylists = db.Partylists, depts = Rules.Depts,
            positions = db.Positions.OrderBy(p => p.Order).Select(p => new
            {
                p.Id, p.Name, p.Type, p.Order, p.Dept, p.Course, p.Year, p.Seats, scope = Rules.Scope(p),
                candidates = db.Candidates.Count(c => c.PositionId == p.Id)
            }),
            candidates = db.Candidates
        }));

        g.MapPost("/positions", (PositionReq r, Store s) => s.Write(db =>
        {
            Unlocked(db); var dept = ValidatePosition(db, r);
            var p = new Position { Id = db.NextId++, Name = r.Name!.Trim(), Type = r.Type!, Dept = dept, Course = Blank(r.Course), Year = r.Year, Seats = r.Seats ?? 1, Order = r.Order ?? (db.Positions.Count == 0 ? 1 : db.Positions.Max(x => x.Order) + 1) };
            db.Positions.Add(p);
            return p;
        }));
        g.MapPut("/positions/{id:int}", (int id, PositionReq r, Store s) => s.Write(db =>
        {
            Unlocked(db); var dept = ValidatePosition(db, r);
            var p = db.Positions.FirstOrDefault(x => x.Id == id) ?? throw new ApiError(404, "Position not found.");
            if (db.Votes.Any(v => v.PositionId == id) && (p.Dept != dept || p.Course != Blank(r.Course) || p.Year != r.Year)) throw new ApiError(423, "Eligibility can't change after votes were cast for this position.");
            if (db.Votes.Any(v => v.PositionId == id) && r.Seats != null && r.Seats != p.Seats) throw new ApiError(423, "The number of winners can't change after votes were cast for this position.");
            p.Name = r.Name!.Trim(); p.Type = r.Type!; p.Dept = dept; p.Course = Blank(r.Course); p.Year = r.Year; if (r.Order != null) p.Order = r.Order.Value; if (r.Seats != null) p.Seats = r.Seats.Value;
            return p;
        }));
        g.MapDelete("/positions/{id:int}", (int id, Store s) => s.Write(db =>
        {
            Unlocked(db);
            if (db.Votes.Any(v => v.PositionId == id)) throw new ApiError(423, "This position already has votes and can't be deleted.");
            db.Candidates.RemoveAll(c => c.PositionId == id);
            db.Positions.RemoveAll(p => p.Id == id);
            return new { ok = true };
        }));

        g.MapPost("/partylists", (PartylistReq r, Store s) => s.Write(db =>
        {
            Unlocked(db); ValidatePartylist(r);
            if (db.Partylists.Any(x => x.Name.Equals(r.Name!.Trim(), StringComparison.OrdinalIgnoreCase))) throw new ApiError(409, "There's already a party-list with this name.");
            var p = new Partylist { Id = db.NextId++, Name = r.Name!.Trim(), Short = (r.Short ?? r.Name!).Trim().ToUpperInvariant(), Color = r.Color!, Motto = r.Motto?.Trim() ?? "" };
            db.Partylists.Add(p);
            return p;
        }));
        g.MapPut("/partylists/{id:int}", (int id, PartylistReq r, Store s) => s.Write(db =>
        {
            Unlocked(db); ValidatePartylist(r);
            var p = db.Partylists.FirstOrDefault(x => x.Id == id) ?? throw new ApiError(404, "Party-list not found.");
            if (db.Partylists.Any(x => x.Id != id && x.Name.Equals(r.Name!.Trim(), StringComparison.OrdinalIgnoreCase))) throw new ApiError(409, "There's already a party-list with this name.");
            p.Name = r.Name!.Trim(); p.Short = (r.Short ?? r.Name!).Trim().ToUpperInvariant(); p.Color = r.Color!; p.Motto = r.Motto?.Trim() ?? "";
            return p;
        }));
        g.MapDelete("/partylists/{id:int}", (int id, Store s, IWebHostEnvironment env) =>
        {
            var logo = s.Write(db =>
            {
                Unlocked(db);
                var p = db.Partylists.FirstOrDefault(x => x.Id == id);
                foreach (var c in db.Candidates.Where(c => c.PartylistId == id)) c.PartylistId = null; // members become Independent
                db.Partylists.RemoveAll(p => p.Id == id);
                return p?.Logo;
            });
            Uploads.Delete(logo, env.WebRootPath);
            return Results.Ok(new { ok = true });
        });

        g.MapPost("/partylists/{id:int}/logo", async (int id, HttpRequest req, Store s, IWebHostEnvironment env) =>
        {
            s.Read(db => { Unlocked(db); return db.Partylists.FirstOrDefault(p => p.Id == id) ?? throw new ApiError(404, "Party-list not found."); });
            var form = await req.ReadFormAsync();
            var url = await Uploads.SaveImage(form.Files.FirstOrDefault(), env.WebRootPath, $"party-{id}", 3);
            var old = s.Write(db => { var p = db.Partylists.First(x => x.Id == id); var o = p.Logo; p.Logo = url; return o; });
            Uploads.Delete(old, env.WebRootPath);
            return Results.Ok(new { logo = url });
        });
        g.MapDelete("/partylists/{id:int}/logo", (int id, Store s, IWebHostEnvironment env) =>
        {
            var old = s.Write(db => { Unlocked(db); var p = db.Partylists.FirstOrDefault(x => x.Id == id) ?? throw new ApiError(404, "Party-list not found."); var o = p.Logo; p.Logo = null; return o; });
            Uploads.Delete(old, env.WebRootPath);
            return Results.Ok(new { ok = true });
        });

        g.MapPost("/candidates", (CandidateReq r, Store s) => s.Write(db =>
        {
            Unlocked(db); ValidateCandidate(db, r);
            if (db.Candidates.Any(x => x.PositionId == r.PositionId && x.Name.Equals(r.Name!.Trim(), StringComparison.OrdinalIgnoreCase))) throw new ApiError(409, "This candidate is already listed for that position.");
            var c = new Candidate { Id = db.NextId++, Name = r.Name!.Trim(), PositionId = r.PositionId, PartylistId = r.PartylistId, Course = r.Course!, Year = r.Year, Section = Rules.NormalizeSection(Rules.CourseOf(db, r.Course).Dept, r.Year, r.Section), Platform = r.Platform?.Trim() ?? "" };
            db.Candidates.Add(c);
            return c;
        }));
        g.MapPut("/candidates/{id:int}", (int id, CandidateReq r, Store s) => s.Write(db =>
        {
            Unlocked(db); ValidateCandidate(db, r);
            var c = db.Candidates.FirstOrDefault(x => x.Id == id) ?? throw new ApiError(404, "Candidate not found.");
            if (db.Candidates.Any(x => x.Id != id && x.PositionId == r.PositionId && x.Name.Equals(r.Name!.Trim(), StringComparison.OrdinalIgnoreCase))) throw new ApiError(409, "This candidate is already listed for that position.");
            if (c.PositionId != r.PositionId && db.Votes.Any(v => v.CandidateId == id)) throw new ApiError(423, "This candidate already has votes; the position can't change.");
            c.Name = r.Name!.Trim(); c.PositionId = r.PositionId; c.PartylistId = r.PartylistId; c.Course = r.Course!; c.Year = r.Year;
            c.Section = Rules.NormalizeSection(Rules.CourseOf(db, r.Course).Dept, r.Year, r.Section); c.Platform = r.Platform?.Trim() ?? "";
            return c;
        }));
        g.MapDelete("/candidates/{id:int}", (int id, Store s) => s.Write(db =>
        {
            Unlocked(db);
            if (db.Votes.Any(v => v.CandidateId == id)) throw new ApiError(423, "This candidate already has votes and can't be deleted.");
            db.Candidates.RemoveAll(c => c.Id == id);
            return new { ok = true };
        }));

        g.MapPost("/candidates/{id:int}/photo", async (int id, HttpRequest req, Store s, IWebHostEnvironment env) =>
        {
            s.Read(db => { Unlocked(db); return db.Candidates.FirstOrDefault(c => c.Id == id) ?? throw new ApiError(404, "Candidate not found."); });
            var form = await req.ReadFormAsync();
            var url = await Uploads.SaveImage(form.Files.FirstOrDefault(), env.WebRootPath, $"cand-{id}", 5);
            var old = s.Write(db => { var c = db.Candidates.FirstOrDefault(x => x.Id == id) ?? throw new ApiError(404, "Candidate not found."); var o = c.Photo; c.Photo = url; return o; });
            Uploads.Delete(old, env.WebRootPath);
            return Results.Ok(new { photo = url });
        });
        g.MapDelete("/candidates/{id:int}/photo", (int id, Store s, IWebHostEnvironment env) =>
        {
            var old = s.Write(db => { Unlocked(db); var c = db.Candidates.FirstOrDefault(x => x.Id == id) ?? throw new ApiError(404, "Candidate not found."); var o = c.Photo; c.Photo = null; return o; });
            Uploads.Delete(old, env.WebRootPath);
            return Results.Ok(new { ok = true });
        });
    }

    // ---------------- helpers ----------------
    // ---------------- helpers ----------------
    /// <summary>The open election's voter list: who is in it, and whether they voted.</summary>
    static Dictionary<string, Voter> RollOf(Store s) => s.Read(db => db.Voters.ToDictionary(v => v.StudentNo, v => new Voter { HasVoted = v.HasVoted, VotedAt = v.VotedAt, Ticket = v.Ticket, LinkSentAt = v.LinkSentAt }));

    /// <summary>A campus student with their status in the open election.</summary>
    static Voter View(Voter st, Dictionary<string, Voter> roll)
    {
        roll.TryGetValue(st.StudentNo, out var r);
        return new Voter { StudentNo = st.StudentNo, Name = st.Name, Course = st.Course, Dept = st.Dept, Year = st.Year, Section = st.Section, Email = st.Email, CodeEnc = st.CodeEnc, HasVoted = r?.HasVoted == true, VotedAt = r?.VotedAt, Ticket = r?.Ticket };
    }

    static string? EmailOf(string? e) => string.IsNullOrWhiteSpace(e) ? null : Check.Email(e).ToLowerInvariant();

    static IEnumerable<Voter> Filter(IEnumerable<Voter> vs, string? dept, string? course, int? year, string? section, string? status, string? q, Dictionary<string, Voter>? roll = null)
    {
        if (!string.IsNullOrEmpty(dept)) vs = vs.Where(v => v.Dept == dept);
        if (!string.IsNullOrEmpty(course)) vs = vs.Where(v => v.Course == course);
        if (year is > 0) vs = vs.Where(v => v.Year == year);
        if (!string.IsNullOrEmpty(section)) vs = vs.Where(v => v.Section == section);
        if (status == "voted") vs = vs.Where(v => v.HasVoted);
        if (status == "not-voted") vs = vs.Where(v => !v.HasVoted && (roll == null || roll.ContainsKey(v.StudentNo)));
        if (status == "in" && roll != null) vs = vs.Where(v => roll.ContainsKey(v.StudentNo));
        if (status == "out" && roll != null) vs = vs.Where(v => !roll.ContainsKey(v.StudentNo));
        if (status == "no-email") vs = vs.Where(v => string.IsNullOrEmpty(v.Email));
        if (!string.IsNullOrWhiteSpace(q))
        {
            var t = q.Trim();
            vs = vs.Where(v => v.StudentNo.Contains(t) || v.Name.Contains(t, StringComparison.OrdinalIgnoreCase) || (v.Email ?? "").Contains(t, StringComparison.OrdinalIgnoreCase));
        }
        return vs.OrderBy(v => v.Dept == Rules.College ? 0 : 1).ThenBy(v => v.Course).ThenBy(v => v.Year).ThenBy(v => v.Section).ThenBy(v => v.Name);
    }

    static void Unlocked(Db db)
    {
        if (db.Election.Status == "Open")
            throw new ApiError(423, "Voting is live, so the ballot is locked.");
        if (db.Election.Status == "Scheduled")
            throw new ApiError(423, "The election is scheduled, so the ballot is locked. Move it back to draft in Settings → Election to make changes.");
    }

    static void CheckBallotReady(Db db)
    {
        if (!db.Positions.Any()) throw new ApiError(400, "Add at least one position first.");
        if (!db.Voters.Any()) throw new ApiError(400, "No students can vote in this election yet. Choose who can vote under Election > Who can vote.");
        var empty = db.Positions.Where(p => db.Candidates.All(c => c.PositionId != p.Id)).OrderBy(p => p.Order).Select(p => p.Name + (p.Dept != null && p.Course == null ? $" ({p.Dept})" : "")).ToList();
        if (empty.Count > 0)
            throw new ApiError(400, $"Add at least one candidate (or delete the position) first. No candidates yet: {string.Join(", ", empty.Take(8))}{(empty.Count > 8 ? $" and {empty.Count - 8} more" : "")}.");
    }

    static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;

    static Course ValidateVoter(Db db, VoterReq r)
    {
        Check.Text(r.Name, "Full name", 150);
        var c = Rules.CheckYear(db, r.Course, r.Year);
        if (Rules.NormalizeSection(c.Dept, r.Year, r.Section).Length > 8) throw new ApiError(400, $"{Rules.SectionWord(c.Dept)} is too long (max 8 characters).");
        return c;
    }

    /// <summary>Returns the position's department (taken from the course when one is chosen).</summary>
    static string? ValidatePosition(Db db, PositionReq r)
    {
        Check.Text(r.Name, "Position name", 100);
        if (r.Type is not ("Officer" or "Representative")) throw new ApiError(400, "Choose Officer or Representative.");
        if (r.Seats is < 1 or > 5) throw new ApiError(400, "Number of winners must be 1 to 5.");
        var dept = Blank(r.Dept);
        if (dept != null && !Rules.Depts.Contains(dept)) throw new ApiError(400, "Unknown department.");
        if (!string.IsNullOrWhiteSpace(r.Course))
        {
            var c = Rules.CourseOf(db, r.Course);
            if (dept != null && dept != c.Dept) throw new ApiError(400, $"{c.Code} belongs to {c.Dept}.");
            dept = c.Dept;
            if (r.Year != null && !c.Years.Contains(r.Year.Value)) throw new ApiError(400, $"{c.Code} levels are {string.Join(", ", c.Years.Select(Rules.YearLabel))}.");
        }
        else if (r.Year != null && !db.Courses.Any(c => (dept == null || c.Dept == dept) && c.Years.Contains(r.Year.Value)))
            throw new ApiError(400, "No program in that department has this level.");
        return dept;
    }

    static void ValidatePartylist(PartylistReq r)
    {
        Check.Text(r.Name, "Party-list name", 100);
        Check.Text(r.Short, "Short name", 20, required: false);
        Check.Text(r.Motto, "Motto", 300, required: false);
        if (r.Color == null || !Regex.IsMatch(r.Color, "^#[0-9a-fA-F]{6}$")) throw new ApiError(400, "Pick a party-list color.");
    }

    static void ValidateCandidate(Db db, CandidateReq r)
    {
        Check.Text(r.Name, "Candidate name", 150);
        Check.Text(r.Platform, "Platform", 1000, required: false);
        var p = db.Positions.FirstOrDefault(x => x.Id == r.PositionId) ?? throw new ApiError(400, "Choose a position.");
        if (r.PartylistId != null && db.Partylists.All(x => x.Id != r.PartylistId)) throw new ApiError(400, "Unknown party-list.");
        var course = Rules.CheckYear(db, r.Course, r.Year);
        if (p.Dept != null && p.Dept != course.Dept) throw new ApiError(400, $"{p.Name} is a {p.Dept} position; the candidate must be from {p.Dept}.");
        if (p.Course != null && p.Course != r.Course) throw new ApiError(400, $"{p.Name} is only for {p.Course} students.");
        if (p.Year != null && p.Year != r.Year) throw new ApiError(400, $"{p.Name} is only for {Rules.YearLabel(p.Year.Value)} students.");
    }

    static string Csv(string s) => History.Csv(s);
}
