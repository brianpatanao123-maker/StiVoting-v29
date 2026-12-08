using System.Security.Claims;
using StiVoting.Data;

namespace StiVoting.Api;

public record ClubReq(string? Name, string? Details, string? Election, string? SchoolYear, string? Campus, string[]? Days, string? Opens, string? Closes, string[]? Partylists, VoterRule? Voters);
public record ClubDeleteReq(string? Name);

/// <summary>Organizations page: every election in the system with its party-lists; adding and deleting one.</summary>
public static class ClubsApi
{
    static readonly string[] PartyColors = { "#0072BC", "#C0392B", "#2E8B57", "#8E44AD", "#D35400", "#16A085", "#34495E", "#B7950B" };

    public static void MapClubsApi(this WebApplication app)
    {
        var g = app.MapGroup("/api/admin/clubs").RequireAuthorization("admin");

        g.MapGet("/", (Elections all, HttpContext ctx) => new
        {
            addresses = SettingsApi.VoterNetworks().Select(x => new { url = $"http://{x.Ip}:{ctx.Connection.LocalPort}/", network = x.Network }).ToList(),
            items = all.All.Select(o => o.Store.Read(db => new
            {
                o.Id, o.Name, o.Details, voters = db.Voters.Count, voted = db.Voters.Count(v => v.HasVoted), banner = db.Settings.GetValueOrDefault(SettingsApi.BannerKey),
                election = new { db.Election.Name, db.Election.SchoolYear, db.Election.Date, db.Election.Days, db.Election.Opens, db.Election.Closes, db.Election.Status },
                positions = db.Positions.Count, candidates = db.Candidates.Count,
                partylists = db.Partylists.Select(p => new { p.Name, p.Color, p.Logo, members = db.Candidates.Count(c => c.PartylistId == p.Id) }).ToList(),
            })).ToList(),
        });

        g.MapPost("/", (ClubReq r, Elections all, ClaimsPrincipal user) =>
        {
            var by = all.Council.Read(db => AdminToolsApi.Owner(db, user).Username);
            var name = Check.Text(r.Name, "Organization name", 60);
            var details = Check.Text(r.Details, "Details", 500, required: false);
            var first = new Db { Version = Seed.Version, NextId = 100, Courses = all.Council.Read(c => c.Courses.ToList()) };
            var e = first.Election;
            e.Name = Check.Text(r.Election, "Election name", 200);
            e.SchoolYear = Check.Text(r.SchoolYear, "School year", 50);
            e.Campus = Check.Text(r.Campus, "Campus", 100);
            Schedule.SetDays(first, Check.Days(r.Days));
            e.Opens = Check.Time(r.Opens, "Voting opens");
            e.Closes = Check.Time(r.Closes, "Voting closes");
            if (string.CompareOrdinal(e.Closes, e.Opens) <= 0) throw new ApiError(400, "Voting must close after it opens.");
            foreach (var p in (r.Partylists ?? Array.Empty<string>()).Where(p => !string.IsNullOrWhiteSpace(p)))
            {
                if (first.Partylists.Count >= 20) throw new ApiError(400, "Add up to 20 party-lists here. You can add more later.");
                var n = Check.Text(p, "Party-list name", 100);
                if (first.Partylists.Any(x => x.Name.Equals(n, StringComparison.OrdinalIgnoreCase))) throw new ApiError(400, $"The party-list {n} is listed twice.");
                first.Partylists.Add(new Partylist { Id = first.NextId++, Name = n, Short = (n.Length > 20 ? n[..20] : n).ToUpperInvariant(), Color = PartyColors[first.Partylists.Count % PartyColors.Length], Motto = "" });
            }
            Roll.SetRule(first, (r.Voters ?? VoterRule.All).Clean());
            var o = all.Add(name, details, by, first);
            all.Sync(o);   // its voters, picked from the campus list
            Console.WriteLine($"[organizations] {o.Name} added by {by}.");
            return new { o.Id, o.Name };
        });

        // Header image of an election: its card in Elections, students' My elections, and the banner of its sign-in page.
        g.MapPost("/{id:int}/banner", async (int id, HttpRequest req, Elections all, ClaimsPrincipal user, IWebHostEnvironment env) =>
        {
            all.Council.Read(db => AdminToolsApi.Owner(db, user));
            var o = all.Find(id) ?? throw new ApiError(404, "Organization not found.");
            var form = await req.ReadFormAsync();
            var url = await Uploads.SaveImage(form.Files.FirstOrDefault(), env.WebRootPath, $"banner-org{id}", 8);
            var old = o.Store.Write(db => { var x = db.Settings.GetValueOrDefault(SettingsApi.BannerKey); db.Settings[SettingsApi.BannerKey] = url; return x; });
            Uploads.Delete(old, env.WebRootPath);
            return Results.Ok(new { banner = url });
        });

        g.MapPost("/{id:int}/delete", (int id, ClubDeleteReq r, Elections all, ClaimsPrincipal user) =>
        {
            all.Council.Read(db => AdminToolsApi.Owner(db, user));
            var o = all.Find(id) ?? throw new ApiError(404, "Organization not found.");
            if (r.Name != o.Name) throw new ApiError(400, $"Type {o.Name} exactly to confirm.");
            var backup = all.Delete(o);
            Console.WriteLine($"[organizations] {o.Name} deleted by {user.Identity?.Name}. Backup: {backup}");
            return new { backup };
        });
    }
}
