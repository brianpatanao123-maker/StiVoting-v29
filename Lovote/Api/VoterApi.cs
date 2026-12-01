using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using StiVoting.Data;

namespace StiVoting.Api;

public record VoterLoginReq(string? StudentNo, string? Code);
public record Selection(int PositionId, int? CandidateId);
public record SubmitReq(List<Selection>? Selections);

public static class VoterApi
{
    public const string Scheme = "Voter";

    public static void MapVoterApi(this WebApplication app)
    {
        // Public election header info (used on sign-in pages).
        app.MapGet("/api/public/election", (Store s, Schedule sched) => { sched.Tick(); return s.Read(db => new
        {
            db.Election.Name, db.Election.SchoolYear, db.Election.Campus, db.Election.Date, db.Election.Days,
            db.Election.Opens, db.Election.Closes, db.Election.Status
        }); });

        app.MapPost("/api/voter/login", async (VoterLoginReq req, Organization org, Store store, Schedule sched, HttpContext ctx) =>
        {
            var sn = (req.StudentNo ?? "").Trim();
            var code = (req.Code ?? "").Trim().ToUpperInvariant();
            if (sn.Length == 0 || code.Length == 0) throw new ApiError(400, "Enter your Voter ID and voting code.");
            if (!System.Text.RegularExpressions.Regex.IsMatch(sn, @"^\d{11}$")) throw new ApiError(400, "Your Voter ID is 11 digits.");
            if (code.Length > 20 || !code.All(c => char.IsLetterOrDigit(c) || c == '-')) throw new ApiError(400, "Voting codes use only letters, numbers and a dash.");
            sched.Tick();
            var key = $"v:{org.Id}:{sn}";
            if (Throttle.IsLocked(key)) throw new ApiError(429, $"Too many failed attempts. Please wait {Throttle.LockMinutes} minute(s) and try again.");

            var found = store.Read(db =>
            {
                var v = db.Voters.FirstOrDefault(x => x.StudentNo == sn);
                return v == null ? null : new { v.CodeHash, v.HasVoted, db.Election.Status };
            });
            if (found == null || !Passwords.Verify(code, found.CodeHash))
            {
                Throttle.Fail(key);
                throw new ApiError(401, "Voter ID or voting code is incorrect.");
            }
            Throttle.Reset(key);
            if (!found.HasVoted && found.Status != "Open")
                throw new ApiError(403, found.Status == "Closed" ? "Voting for this election has closed." : store.Read(db => db.Election.Status == "Scheduled"
                    ? $"Voting opens on {Schedule.Window(db.Election).opens:MMMM d} at {Schedule.Window(db.Election).opens:h:mm tt}."
                    : "Voting has not opened yet."));

            await SignIn(ctx, sn, org.Id);
            return Results.Ok(new { hasVoted = found.HasVoted });
        });

        app.MapPost("/api/logout", async (HttpContext ctx) =>
        {
            // ?admin=1 ends the admin session; otherwise only the voter's.
            await ctx.SignOutAsync(ctx.Request.Query.ContainsKey("admin") ? CookieAuthenticationDefaults.AuthenticationScheme : Scheme);
            if (ctx.Request.Query.ContainsKey("admin")) ctx.Response.Cookies.Delete(Elections.Cookie);
            return Results.Ok();
        });

        var voter = app.MapGroup("/api/voter").RequireAuthorization("voter");

        voter.MapGet("/ballot", (Store store, ClaimsPrincipal user) => store.Read(db =>
        {
            var v = CurrentVoter(db, user);
            var positions = db.Positions.Where(p => Rules.IsEligible(p, v)).OrderBy(p => p.Order).ToList();
            var ids = positions.Select(p => p.Id).ToHashSet();
            var cands = db.Candidates.Where(c => ids.Contains(c.PositionId)).ToList();
            return new
            {
                election = db.Election,
                voter = VoterDto(db, v),
                partylists = db.Partylists.Select(pl => new
                {
                    pl.Id, pl.Name, pl.Short, pl.Color, pl.Motto, pl.Logo,
                    members = cands.Count(c => c.PartylistId == pl.Id)
                }),
                independents = cands.Count(c => c.PartylistId == null),
                positions = positions.Select(p => new
                {
                    p.Id, p.Name, p.Type, p.Dept, p.Seats, scope = Rules.Scope(p),
                    candidates = cands.Where(c => c.PositionId == p.Id).OrderBy(c => c.PartylistId ?? 99).Select(c => new
                    {
                        c.Id, c.Name, c.Course, c.Year, c.Section, c.PartylistId, c.Photo, c.Platform
                    })
                })
            };
        }));

        voter.MapPost("/submit", (SubmitReq req, Store store, Schedule sched, ClaimsPrincipal user) =>
        {
            sched.Tick();   // closes voting first if the closing time has passed
            var sel = req.Selections ?? new();
            if (sel.Count > 200) throw new ApiError(400, "Invalid ballot.");
            var ticket = store.Write(db =>
            {
                var v = CurrentVoter(db, user);
                // --- validation (nothing is changed until every check passes) ---
                if (v.HasVoted) throw new ApiError(409, "A ballot has already been submitted for this Voter ID.");
                if (db.Election.Status != "Open") throw new ApiError(403, "Voting is not open.");
                var eligible = db.Positions.Where(p => Rules.IsEligible(p, v)).ToList();
                foreach (var p in eligible)
                {
                    // One Abstain, or 1 up to Seats different candidates (e.g. pick up to 2 Peace Officers).
                    var mine = sel.Where(x => x.PositionId == p.Id).ToList();
                    if (mine.Count == 0) throw new ApiError(400, $"Please choose a candidate or Abstain for {p.Name}.");
                    if (mine.Any(x => x.CandidateId == null) ? mine.Count > 1 : mine.Count > p.Seats || mine.Select(x => x.CandidateId).Distinct().Count() != mine.Count)
                        throw new ApiError(400, p.Seats == 1 ? $"Only one choice is allowed for {p.Name}." : $"Choose up to {p.Seats} different candidates, or Abstain, for {p.Name}.");
                    if (mine.Any(s => s.CandidateId != null && !db.Candidates.Any(c => c.Id == s.CandidateId && c.PositionId == p.Id)))
                        throw new ApiError(400, $"Invalid choice for {p.Name}.");
                }
                if (sel.Any(s => eligible.All(p => p.Id != s.PositionId))) throw new ApiError(400, "Ballot contains a position you are not eligible for.");

                // --- record anonymously: votes are inserted at random positions and never store the voter ---
                foreach (var s in sel)
                    db.Votes.Insert(Random.Shared.Next(db.Votes.Count + 1), new Vote { PositionId = s.PositionId, CandidateId = s.CandidateId });
                v.HasVoted = true;
                v.VotedAt = DateTime.UtcNow;
                v.Ticket = $"CV{(db.Election.Date.Length >= 4 ? db.Election.Date[2..4] : "26")}-{db.NextTicket++:000000}";
                return v.Ticket;
            });
            return Results.Ok(new { ticket });
        });

        voter.MapGet("/receipt", (Store store, ClaimsPrincipal user) => store.Read(db =>
        {
            var v = CurrentVoter(db, user);
            if (!v.HasVoted) throw new ApiError(404, "No ballot submitted yet.");
            return new { voter = VoterDto(db, v), election = db.Election, v.Ticket, v.VotedAt };
        }));
    }

    static object VoterDto(Db db, Voter v) => new
    {
        v.StudentNo, v.Name, v.Course, v.Dept,
        courseName = db.Courses.FirstOrDefault(c => c.Code == v.Course)?.Name ?? v.Course,
        v.Year, yearLabel = Rules.YearLabel(v.Year), v.Section, v.HasVoted
    };

    static Voter CurrentVoter(Db db, ClaimsPrincipal user) =>
        db.Voters.FirstOrDefault(v => v.StudentNo == user.Identity!.Name) ?? throw new ApiError(401, "Session expired. Please sign in again.");

    static Task SignIn(HttpContext ctx, string name, int election)
    {
        var claims = new List<Claim> { new(ClaimTypes.Name, name), new(ClaimTypes.Role, "voter"), new(Elections.Claim, election.ToString()) };
        var id = new ClaimsIdentity(claims, Scheme);
        return ctx.SignInAsync(Scheme, new ClaimsPrincipal(id));
    }
}
