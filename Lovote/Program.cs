using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using StiVoting.Api;
using StiVoting.Data;

// Clicking inside the server window would select text (QuickEdit) and freeze the server until Esc.
if (OperatingSystem.IsWindows() && GetConsoleMode(GetStdHandle(-10), out var mode)) SetConsoleMode(GetStdHandle(-10), (mode & ~0x40u) | 0x80u);
[System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern nint GetStdHandle(int which);
[System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetConsoleMode(nint console, out uint mode);
[System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool SetConsoleMode(nint console, uint mode);

var builder = WebApplication.CreateBuilder(args);

// ---------------- Database: Microsoft SQL Server (StiVotingDB) ----------------
// Connection string is in appsettings.json → "ConnectionStrings:StiVotingDb".
// Create the database first by running Database/StiVotingDB.sql in SSMS.
var connectionString = builder.Configuration.GetConnectionString("StiVotingDb");
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.WriteLine("Missing ConnectionStrings:StiVotingDb in appsettings.json.");
    return 1;
}
var connect = SqlServer.Connector(connectionString);
var legacyDir = Path.Combine(builder.Environment.ContentRootPath, "App_Data");   // data from the earlier file version, if any
Council store;
Elections elections;
var giveUp = DateTime.UtcNow.AddSeconds(90);
retry:
SqlKeys keys;
try
{
    keys = new SqlKeys(connect);
    keys.ImportLegacyKeys(Path.Combine(legacyDir, "keys"));
    store = new Council(connect, Path.Combine(builder.Environment.ContentRootPath, "SeedData"), legacyDir);
    elections = new Elections(connect, store);
}
// A busy laptop, or SQL Server still starting, can be slow to answer. Anything else (no database, no access) is reported at once.
catch (Exception ex) when (DateTime.UtcNow < giveUp && SqlIsSlow(ex))
{
    Console.WriteLine("  SQL Server is slow to answer. Closing other programs helps. Trying again...");
    Thread.Sleep(3000);
    goto retry;
}
catch (SchemaOutdatedException ex)
{
    Console.ForegroundColor = ConsoleColor.Yellow;
    Console.WriteLine();
    Console.WriteLine("  The database must be upgraded for this version of the app.");
    Console.WriteLine($"  {ex.Message}");
    Console.ResetColor();
    Console.WriteLine();
    Console.WriteLine("  In SSMS, open and run these files from the Database\\upgrades\\upgrade-2026-11 folder, in order:");
    Console.WriteLine("    00-BACKUP-FIRST.sql   (makes a backup)");
    Console.WriteLine("    01-UPGRADE.sql        (adds the new columns and tables, keeps all data)");
    Console.WriteLine("    02-VALIDATE.sql       (every row should say OK)");
    Console.WriteLine("  Then start the server again.");
    Console.WriteLine();
    return 1;
}
catch (Exception ex) when (ex is not ApiError)
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine();
    Console.WriteLine("  Can't use the SQL Server database.");
    Console.WriteLine($"  {ex.Message}");
    Console.ResetColor();
    Console.WriteLine();
    if (SqlIsSlow(ex)) Console.WriteLine("  SQL Server didn't answer for over a minute. Close other programs to free memory, then start LoVote again. If it still fails, check that:");
    else Console.WriteLine("  Check that:");
    Console.WriteLine("   1. SQL Server is running (Windows: Services → \"SQL Server (SQLEXPRESS)\" → Running).");
    Console.WriteLine("   2. You ran Database\\StiVotingDB.sql in SSMS (it creates the database StiVotingDB).");
    Console.WriteLine("   3. The server name in appsettings.json matches the one you use in SSMS,");
    Console.WriteLine($"      currently: {connectionString}");
    Console.WriteLine();
    return 1;
}
builder.Services.AddSingleton(store);
builder.Services.AddSingleton(elections);
builder.Services.AddHttpContextAccessor();
// Store, History and Schedule belong to the election this request is for.
builder.Services.AddScoped(sp => elections.Of(sp.GetRequiredService<IHttpContextAccessor>().HttpContext!));
builder.Services.AddScoped(sp => sp.GetRequiredService<Organization>().Store);
builder.Services.AddScoped(sp => sp.GetRequiredService<Organization>().History);
builder.Services.AddScoped(sp => sp.GetRequiredService<Organization>().Schedule);
builder.Services.AddSingleton(new Tokens(connect));
builder.Services.AddSingleton<AppConfig>();
builder.Services.AddSingleton<Mailer>();
builder.Services.AddHostedService<ScheduleLoop>();

// Encryption keys for viewable voting codes (and sign-in cookies) — kept in SQL Server too.
builder.Services.AddDataProtection().SetApplicationName("StiVoting");
builder.Services.Configure<Microsoft.AspNetCore.DataProtection.KeyManagement.KeyManagementOptions>(o => o.XmlRepository = keys);
builder.Services.AddSingleton<CodeVault>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "stivote.auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Strict;
        // The longest admin idle time allowed in Security settings; the page's own idle timer signs out sooner.
        o.ExpireTimeSpan = TimeSpan.FromMinutes(120);
        o.SlidingExpiration = true;
        // APIs answer 401/403 instead of redirecting.
        o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
    })
    // Voters get their own cookie, so a voter tab signing in or out never ends the admin's session.
    .AddCookie(StiVoting.Api.VoterApi.Scheme, o =>
    {
        o.Cookie.Name = "stivote.voter";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Strict;
        o.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        o.SlidingExpiration = true;
        o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
        o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
    });
builder.Services.AddAuthorization(o =>
{
    o.AddPolicy("voter", p => p.AddAuthenticationSchemes(StiVoting.Api.VoterApi.Scheme).RequireRole("voter"));
    o.AddPolicy("admin", p => p.RequireRole("admin"));
});

var app = builder.Build();
app.Services.GetRequiredService<AppConfig>();   // applies the saved security settings

// Make sure every voter has a code the admin can view.
foreach (var o in elections.All) app.Services.GetRequiredService<CodeVault>().EnsureCodes(o.Store);

// Security headers on every response: no framing by other sites, no MIME guessing,
// scripts and styles only from this server.
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "same-origin";
    h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    h["Content-Security-Policy"] = "default-src 'self'; img-src 'self' data: blob:; style-src 'self' 'unsafe-inline'; script-src 'self' 'unsafe-inline'; connect-src 'self'; font-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
    if (ctx.Request.Path.StartsWithSegments("/api")) h["Cache-Control"] = "no-store";
    await next();
});

// Turn ApiError into { error: "..." } JSON with the right status code.
app.Use(async (ctx, next) =>
{
    try { await next(); }
    catch (BadHttpRequestException)
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsJsonAsync(new { error = "The request wasn't valid. Check the form and try again." });
    }
    catch (ApiError e)
    {
        ctx.Response.StatusCode = e.Status;
        await ctx.Response.WriteAsJsonAsync(new { error = e.Message });
    }
});

// Admin pages and admin API only answer requests made on this laptop (see appsettings.json).
var adminLocalOnly = app.Configuration.GetValue("Voting:AdminOnlyOnThisLaptop", true);
var ownAddresses = AllOwnAddresses().ToHashSet();
app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path;
    if (adminLocalOnly && (path.StartsWithSegments("/admin") || path.StartsWithSegments("/api/admin")))
    {
        var ip = ctx.Connection.RemoteIpAddress;
        if (ip != null && ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (ip != null && (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal)) ip = new IPAddress(ip.GetAddressBytes()); // ignore the %scope part
        bool onThisLaptop = ip == null || IPAddress.IsLoopback(ip) || ownAddresses.Contains(ip);
        if (!onThisLaptop)
        {
            ctx.Response.StatusCode = 403;
            if (path.StartsWithSegments("/api")) { await ctx.Response.WriteAsJsonAsync(new { error = "Admin is only available on the server laptop." }); return; }
            ctx.Response.ContentType = "text/html; charset=utf-8";
            await ctx.Response.WriteAsync("<!doctype html><meta name=viewport content='width=device-width'><title>Not available</title><body style='font-family:system-ui;padding:40px;color:#13213A'><h2>Admin is only available on the server laptop.</h2><p><a href='/'>Go to voter sign-in</a></p>");
            return;
        }
    }
    await next();
});

app.UseDefaultFiles();
// After an update, browsers that still hold old copies of the pages are told once to drop
// their cached files (works on the server laptop: http://localhost counts as secure).
app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path.Value ?? "";
    if ((path.StartsWith("/api/") || path == "/" || path.EndsWith(".html")) && ctx.Request.Cookies["sti_build"] != StiVoting.Api.AppInfo.Version)
    {
        ctx.Response.OnStarting(() =>
        {
            ctx.Response.Headers["Clear-Site-Data"] = "\"cache\"";
            ctx.Response.Cookies.Append("sti_build", StiVoting.Api.AppInfo.Version, new CookieOptions { Path = "/", MaxAge = TimeSpan.FromDays(365), HttpOnly = true, SameSite = SameSiteMode.Lax, IsEssential = true });
            return Task.CompletedTask;
        });
    }
    await next();
});

// Pages, scripts and styles: the browser must check for a newer copy every time
// (a quick "not changed" answer when nothing changed), so an update shows right away.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = c =>
    {
        var ext = Path.GetExtension(c.File.Name).ToLowerInvariant();
        if (ext is ".html" or ".js" or ".css" or ".json")
            c.Context.Response.Headers["Cache-Control"] = "no-cache";
    },
});
app.UseAuthentication();
// An admin who was turned off (or deleted) is signed out on their next request.
app.Use(async (ctx, next) =>
{
    if (ctx.User.IsInRole("admin") && ctx.Request.Path.StartsWithSegments("/api/admin"))
    {
        var name = ctx.User.Identity?.Name ?? "";
        var active = store.Read(db => db.Admins.Any(a => a.Username.Equals(name, StringComparison.OrdinalIgnoreCase) && a.Status == "Active"));
        // "Sign out all admins" (Security settings) makes older sign-ins invalid.
        var cfgSvc = ctx.RequestServices.GetRequiredService<AppConfig>();
        if (active && ctx.User.FindFirst("sv")?.Value != cfgSvc.SessionVersion.ToString()) active = false;
        // "Sign out my other devices" (My profile) makes this admin's older sign-ins invalid.
        if (active && store.Read(db => StiVoting.Api.ProfileApi.IsRevoked(db, ctx.User))) active = false;
        if (!active)
        {
            await Microsoft.AspNetCore.Authentication.AuthenticationHttpContextExtensions.SignOutAsync(ctx, CookieAuthenticationDefaults.AuthenticationScheme);
            ctx.User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity());
        }
    }
    await next();
});
app.UseAuthorization();

app.MapVoterApi();
app.MapAuthApi();
app.MapAdminApi();
app.MapSettingsApi();
app.MapExternalAuthApi();
app.MapAdminToolsApi();
app.MapProfileApi();
app.MapImportApi();
app.MapClubsApi();

// Show the addresses other computers should open.
app.Lifetime.ApplicationStarted.Register(() =>
{
    var port = app.Urls.Select(u => new Uri(u.Replace("0.0.0.0", "localhost").Replace("[::]", "localhost").Replace("*", "localhost")).Port).FirstOrDefault(5080);
    Console.WriteLine();
    Console.WriteLine("==============================================================");
    Console.WriteLine("  STI Voting server is running. Keep this window open.");
    Console.WriteLine($"  Admin (this laptop only):  http://localhost:{port}/admin/login.html");
    var lan = LocalAddresses().ToList();
    if (lan.Count == 0) Console.WriteLine("  No network found — connect the laptop to the router/Wi-Fi.");
    foreach (var ip in lan) Console.WriteLine($"  Voters on the network open:  http://{ip}:{port}");
    Console.WriteLine("==============================================================");
    Console.WriteLine();
});

app.Run();
return 0;

// Timed out (-2, 258), not reachable yet (-1, 2, 53), or the database is still opening (921, 922).
static bool SqlIsSlow(Exception ex) => (ex as Microsoft.Data.SqlClient.SqlException ?? ex.InnerException as Microsoft.Data.SqlClient.SqlException)?.Number is -2 or 258 or -1 or 2 or 53 or 921 or 922;

// Every address of this laptop (IPv4 and IPv6), used to recognise requests made on the laptop itself.
static IEnumerable<IPAddress> AllOwnAddresses() =>
    NetworkInterface.GetAllNetworkInterfaces()
        .SelectMany(n => n.GetIPProperties().UnicastAddresses)
        .Select(a => { var ip = a.Address; if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal) ip = new IPAddress(ip.GetAddressBytes()); return ip; })
        .Append(IPAddress.Loopback).Append(IPAddress.IPv6Loopback);

static IEnumerable<IPAddress> LocalAddresses() =>
    NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .SelectMany(n => n.GetIPProperties().UnicastAddresses)
        .Select(a => a.Address)
        .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a) && !a.ToString().StartsWith("169.254."));
