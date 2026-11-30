using System.Security.Claims;
using StiVoting.Data;

namespace StiVoting.Api;

public record EmailLoginReq(string? Email, string? Username, string? Password);
public record SignupReq(string? Name, string? Email, string? Password);
public record CodeReq(string? Email, string? Code);
public record EmailReq(string? Email);
public record ResetPwReq(string? Email, string? Code, string? Password);
public record InviteReq(string? Email, string? Name, string? Role);
public record AcceptInviteReq(string? Email, string? Token, string? Name, string? Password, string? Username);
public record RoleReq(string? Role);
public record SetEmailReq(string? Email, string? Password);

/// <summary>
/// Admin accounts: sign in with e-mail, invitation-only accounts (a Head Admin invites an e-mail, which gets a one-time link),
/// forgot / reset password with an e-mailed code, and Owner tools to approve, invite and disable admins.
/// Every route is under /api/admin, so it only answers on the server laptop.
/// </summary>
public static class AuthApi
{
    const string Generic = "If that e-mail belongs to an admin account, a 6-digit code is on its way. Check your inbox (and spam).";

    public static void MapAuthApi(this WebApplication app)
    {
        // ---------------- Sign in ----------------
        app.MapPost("/api/admin/login", async (EmailLoginReq req, Council store, AppConfig cfg, HttpContext ctx) =>
        {
            var id = (req.Email ?? req.Username ?? "").Trim().ToLowerInvariant();
            if (id.Length == 0 || id.Length > 254 || string.IsNullOrEmpty(req.Password)) throw new ApiError(400, "Enter your e-mail and password.");
            var key = "a:" + id;
            if (Throttle.IsLocked(key)) throw new ApiError(429, $"Too many failed attempts. Please wait {Throttle.LockMinutes} minute(s).");
            var a = store.Read(db => FindLogin(db, id));
            if (a == null || a.PasswordHash == Admin.NoPassword || !Passwords.Verify(req.Password ?? "", a.PasswordHash))
            {
                Throttle.Fail(key);
                throw new ApiError(401, "E-mail or password is incorrect.");
            }
            Throttle.Reset(key);
            if (a.Status == "Pending")
                throw new ApiError(403, a.EmailVerified ? "Your account is waiting for a Head Admin to approve it." : "This account was never finished. Ask a Head Admin to send you an invitation.");
            if (a.Status != "Active") throw new ApiError(403, "This admin account is turned off. Ask a Head Admin to turn it back on.");
            store.Write(db => { db.Admins.First(x => x.Username == a.Username).LastLoginAt = DateTime.UtcNow; return 0; });
            await ProfileApi.SignInAdmin(ctx, store, cfg, a.Username, "password");
            return Results.Ok();
        });

        var auth = app.MapGroup("/api/admin/auth");

        // ---------------- Admin accounts are by invitation only ----------------
        // Anyone can no longer create an account. A Head Admin invites an e-mail; that e-mail gets a link,
        // and only that link (for that e-mail) can create the account.
        auth.MapPost("/signup", () =>
            Results.Json(new { error = "Admin accounts are by invitation only. Ask a Head Admin to invite your e-mail address." }, statusCode: 403));

        // Checks an invitation link before showing the "create your account" form.
        auth.MapGet("/invite", (string? email, string? token, Council store, Tokens tokens, HttpContext ctx) =>
        {
            var key = "invite:" + (ctx.Connection.RemoteIpAddress?.ToString() ?? "");
            if (Throttle.IsLocked(key)) throw new ApiError(429, $"Too many tries. Please wait {Throttle.LockMinutes} minute(s).");
            var em = Check.Email(email);
            var a = store.Read(db => db.Admins.FirstOrDefault(x => x.Email == em && x.Status == "Invited"));
            var exp = a == null ? null : tokens.CheckInvite(a.Username, token, consume: false);
            if (a == null || exp == null)
            {
                Throttle.Fail(key);
                throw new ApiError(400, "This invitation link isn't valid anymore. It may have expired, been used, or been replaced by a newer invitation. Ask the Owner to send a new one.");
            }
            var by = store.Read(db => db.Admins.FirstOrDefault(x => x.Username == a.ApprovedBy)?.Name);
            return Results.Ok(new { email = a.Email, name = a.Name, role = a.Role, invitedBy = by, expiresAt = exp });
        });

        // Creates the invited admin's account. Clicking the e-mailed link proves the e-mail, so no code is needed.
        auth.MapPost("/invite/accept", async (AcceptInviteReq req, Council store, Tokens tokens, AppConfig cfg, HttpContext ctx) =>
        {
            var key = "invite:" + (ctx.Connection.RemoteIpAddress?.ToString() ?? "");
            if (Throttle.IsLocked(key)) throw new ApiError(429, $"Too many tries. Please wait {Throttle.LockMinutes} minute(s).");
            var email = Check.Email(req.Email);
            var name = Check.Text(req.Name, "Full name", 100);
            var pw = Check.Password(req.Password, email);
            var a = store.Read(db => db.Admins.FirstOrDefault(x => x.Email == email && x.Status == "Invited"));
            // Check the chosen username before the link is used up, so a taken name can simply be changed.
            var username = a == null ? "" : store.Read(db => CheckUsername(db, req.Username, a.Username));
            if (a == null || tokens.CheckInvite(a.Username, req.Token, consume: true) == null)
            {
                Throttle.Fail(key);
                throw new ApiError(400, "This invitation link isn't valid anymore. Ask the Head Admin to send a new one.");
            }
            Throttle.Reset(key);
            var hash = Passwords.Hash(pw);
            store.Write(db =>
            {
                var x = db.Admins.First(y => y.Username == a.Username);
                x.Name = name; x.PasswordHash = hash; x.EmailVerified = true; x.Status = "Active";
                x.ApprovedAt ??= DateTime.UtcNow; x.LastLoginAt = DateTime.UtcNow;
                return 0;
            });
            Rename(store, a.Username, username);
            await ProfileApi.SignInAdmin(ctx, store, cfg, username, "password");
            // Google / Microsoft sign-in needs nothing more: it matches this account by its e-mail.
            var g = cfg.Get<AppConfig.OAuth>(AppConfig.GoogleKey);
            var m = cfg.Get<AppConfig.OAuth>(AppConfig.MicrosoftKey);
            return Results.Ok(new { ok = true, name, username, google = !string.IsNullOrEmpty(g?.ClientId), microsoft = !string.IsNullOrEmpty(m?.ClientId) });
        });

        auth.MapPost("/verify", async (CodeReq req, Council store, Tokens tokens, Mailer mail) =>
        {
            var email = Check.Email(req.Email);
            var key = "verify:" + email;
            if (Throttle.IsLocked(key)) throw new ApiError(429, $"Too many wrong codes. Please wait {Throttle.LockMinutes} minute(s).");
            var a = store.Read(db => db.Admins.FirstOrDefault(x => x.Email == email));
            if (a == null || !tokens.Use(a.Username, Tokens.VerifyEmail, req.Code))
            {
                Throttle.Fail(key);
                throw new ApiError(400, "That code is wrong or has expired. Check it, or ask for a new code.");
            }
            Throttle.Reset(key);
            var (status, owners) = store.Write(db =>
            {
                var x = db.Admins.First(y => y.Username == a.Username);
                x.EmailVerified = true;
                if (x.Status == "Invited") { x.Status = "Active"; x.ApprovedAt ??= DateTime.UtcNow; }
                var o = db.Admins.Where(y => y.IsOwner && y.Status == "Active" && y.Email != null && y.EmailVerified).Select(y => y.Email!).ToList();
                return (x.Status, o);
            });
            if (status == "Pending")
            {
                foreach (var o in owners)
                {
                    try { await mail.Send(o, "Admin access request", "Someone asked for admin access", $"{a.Name} ({a.Email}) created an admin account. Open Settings → Administrators on the server laptop to approve or decline it."); }
                    catch (ApiError) { /* the request still shows in Settings */ }
                }
                return Results.Ok(new { status, message = "E-mail confirmed. A Head Admin needs to approve your account before you can sign in." });
            }
            return Results.Ok(new { status, message = "E-mail confirmed. You can sign in now." });
        });

        auth.MapPost("/resend", async (EmailReq req, Council store, Tokens tokens, Mailer mail, HttpContext ctx) =>
        {
            var email = Check.Email(req.Email);
            var a = store.Read(db => db.Admins.FirstOrDefault(x => x.Email == email && !x.EmailVerified && x.PasswordHash != Admin.NoPassword));
            if (a != null)
            {
                var code = tokens.Create(a.Username, Tokens.VerifyEmail, ctx.Connection.RemoteIpAddress?.ToString());
                await mail.Send(email, "Your verification code", "Confirm your e-mail", "Enter this code on the sign-up page to confirm your e-mail address.", code);
            }
            return Results.Ok(new { message = Generic });
        });

        // ---------------- Forgot password ----------------
        auth.MapPost("/forgot", async (EmailReq req, Council store, Tokens tokens, Mailer mail, HttpContext ctx) =>
        {
            var email = Check.Email(req.Email);
            var a = store.Read(db => db.Admins.FirstOrDefault(x => x.Email == email && x.Status == "Active"));
            if (a != null)
            {
                try
                {
                    var code = tokens.Create(a.Username, Tokens.ResetPassword, ctx.Connection.RemoteIpAddress?.ToString());
                    await mail.Send(email, "Reset your admin password", "Password reset", $"Hi {a.Name}, enter this code to choose a new password.", code);
                }
                catch (ApiError e) when (e.Status == 429) { /* same answer either way, so nobody can test which e-mails exist */ }
            }
            return Results.Ok(new { message = Generic, outbox = !mail.Configured });
        });

        auth.MapPost("/reset", async (ResetPwReq req, Council store, Tokens tokens, AppConfig cfg, HttpContext ctx) =>
        {
            var email = Check.Email(req.Email);
            var pw = Check.Password(req.Password, email);
            var key = "reset:" + email;
            if (Throttle.IsLocked(key)) throw new ApiError(429, $"Too many wrong codes. Please wait {Throttle.LockMinutes} minute(s).");
            var a = store.Read(db => db.Admins.FirstOrDefault(x => x.Email == email && x.Status == "Active"));
            if (a == null || !tokens.Use(a.Username, Tokens.ResetPassword, req.Code))
            {
                Throttle.Fail(key);
                throw new ApiError(400, "That code is wrong or has expired. Ask for a new code.");
            }
            Throttle.Reset(key);
            var hash = Passwords.Hash(pw);
            store.Write(db => { var x = db.Admins.First(y => y.Username == a.Username); x.PasswordHash = hash; x.EmailVerified = true; return 0; });
            Throttle.Reset("a:" + email); Throttle.Reset("a:" + a.Username.ToLowerInvariant());
            await ProfileApi.SignInAdmin(ctx, store, cfg, a.Username, "password");
            return Results.Ok(new { message = "Password changed. You're signed in." });
        });

        // ---------------- Signed-in admin: own account ----------------
        var g = app.MapGroup("/api/admin").RequireAuthorization("admin");

        g.MapPost("/password", (PasswordReq req, Council s, ClaimsPrincipal user) =>
        {
            var me = s.Read(db => Me(db, user));
            var pw = Check.Password(req.New, me.Email);
            var hash = Passwords.Hash(pw);
            return s.Write(db =>
            {
                var a = Me(db, user);
                if (!Passwords.Verify(req.Current ?? "", a.PasswordHash)) throw new ApiError(400, "Current password is incorrect.");
                a.PasswordHash = hash;
                return new { ok = true };
            });
        });

        g.MapPost("/account/email", async (SetEmailReq req, Council s, Tokens tokens, Mailer mail, ClaimsPrincipal user, HttpContext ctx) =>
        {
            var email = Check.Email(req.Email);
            var username = s.Write(db =>
            {
                var a = Me(db, user);
                if (!Passwords.Verify(req.Password ?? "", a.PasswordHash)) throw new ApiError(400, "Password is incorrect.");
                if (db.Admins.Any(x => x.Email == email && x.Username != a.Username)) throw new ApiError(409, "Another admin already uses this e-mail.");
                if (a.Email != email) { a.Email = email; a.EmailVerified = false; }
                return a.Username;
            });
            var code = tokens.Create(username, Tokens.VerifyEmail, ctx.Connection.RemoteIpAddress?.ToString());
            await mail.Send(email, "Your verification code", "Confirm your e-mail", "Enter this code in My profile → Account to confirm this e-mail address.", code);
            return Results.Ok(new { message = "We sent a 6-digit code to " + email + ".", outbox = !mail.Configured });
        });

        g.MapPost("/account/verify", (CodeReq req, Council s, Tokens tokens, ClaimsPrincipal user) =>
        {
            var username = s.Read(db => Me(db, user).Username);
            if (!tokens.Use(username, Tokens.VerifyEmail, req.Code)) throw new ApiError(400, "That code is wrong or has expired.");
            s.Write(db => { Me(db, user).EmailVerified = true; return 0; });
            return Results.Ok(new { ok = true });
        });

        // ---------------- Owners: manage administrators ----------------
        g.MapGet("/admins", (Council s, Tokens tokens, ClaimsPrincipal user) =>
        {
            var (me, list) = s.Read(db =>
            {
                var m = Me(db, user);
                return (m, db.Admins.OrderBy(a => a.Status == "Pending" ? 0 : a.Status == "Invited" ? 1 : 2).ThenByDescending(a => a.IsOwner).ThenBy(a => a.Name)
                    .Select(a => new { a.Username, a.Name, a.Email, a.Role, a.Status, a.EmailVerified, a.CreatedAt, a.ApprovedBy, a.ApprovedAt, a.LastLoginAt }).ToList());
            });
            return new
            {
                me = me.Username, canManage = me.IsOwner,
                admins = list.Select(a => new
                {
                    a.Username, a.Name, a.Email, a.Role, a.Status, a.EmailVerified, a.CreatedAt, a.ApprovedBy, a.ApprovedAt, a.LastLoginAt,
                    inviteExpiresAt = a.Status == "Invited" ? tokens.InviteExpiry(a.Username) : null,
                }),
            };
        });

        g.MapPost("/admins/invite", async (InviteReq req, Council s, Tokens tokens, Mailer mail, ClaimsPrincipal user, HttpContext ctx) =>
        {
            var email = Check.Email(req.Email);
            var role = req.Role == "Owner" ? "Owner" : "Admin";
            var name = Check.Text(req.Name, "Name", 100, required: false);
            var (username, inviter, approvedPending) = s.Write(db =>
            {
                var me = Owner(db, user);
                var a = db.Admins.FirstOrDefault(x => x.Email == email);
                if (a != null && a.Status != "Invited")
                {
                    if (a.Status == "Disabled") throw new ApiError(409, "This e-mail has an admin account that is turned off. Turn it back on in the list instead.");
                    if (a.Status != "Pending") throw new ApiError(409, "This e-mail already has an admin account.");
                    // Someone who asked for access before invitations: inviting = approving.
                    if (!a.EmailVerified) throw new ApiError(409, "This person signed up but hasn't confirmed their e-mail yet.");
                    a.Status = "Active"; a.Role = role; a.ApprovedBy = me.Username; a.ApprovedAt = DateTime.UtcNow;
                    return (a.Username, me.Name, true);
                }
                if (a == null) { a = new Admin { Username = NewUsername(db, email), Email = email, PasswordHash = Admin.NoPassword }; db.Admins.Add(a); }
                a.Name = name.Length > 0 ? name : (a.Name is { Length: > 0 } ? a.Name : email.Split('@')[0]);
                a.Status = "Invited"; a.Role = role; a.ApprovedBy = me.Username; a.ApprovedAt = DateTime.UtcNow; a.EmailVerified = false;
                return (a.Username, me.Name, false);
            });
            if (approvedPending) return Results.Ok(new { ok = true, emailed = false, approved = true });
            return await SendInvite(username, email, role, inviter, s, tokens, mail, ctx);
        });

        g.MapPost("/admins/{username}/resend-invite", async (string username, Council s, Tokens tokens, Mailer mail, ClaimsPrincipal user, HttpContext ctx) =>
        {
            var (email, role, inviter) = s.Read(db =>
            {
                var me = Owner(db, user);
                var x = Find(db, username);
                if (x.Status != "Invited" || x.Email == null) throw new ApiError(400, "Only open invitations can be sent again.");
                return (x.Email, x.Role, me.Name);
            });
            return await SendInvite(username, email, role, inviter, s, tokens, mail, ctx);
        });

        g.MapPost("/admins/{username}/approve", async (string username, Council s, Mailer mail, ClaimsPrincipal user) =>
        {
            var a = s.Write(db =>
            {
                var me = Owner(db, user);
                var x = Find(db, username);
                if (x.Status != "Pending") throw new ApiError(400, "Only accounts waiting for approval can be approved.");
                if (!x.EmailVerified) throw new ApiError(400, "This person hasn't confirmed their e-mail yet.");
                x.Status = "Active"; x.ApprovedBy = me.Username; x.ApprovedAt = DateTime.UtcNow;
                return new { x.Email, x.Name };
            });
            if (a.Email != null)
                try { await mail.Send(a.Email, "Your admin account is approved", "You're approved", $"Hi {a.Name}, you can now sign in to the election admin page on the server laptop."); } catch (ApiError) { }
            return Results.Ok(new { ok = true });
        });

        g.MapPost("/admins/{username}/disable", (string username, Council s, ClaimsPrincipal user) => s.Write(db =>
        {
            var me = Owner(db, user);
            var x = Find(db, username);
            if (x.Username == me.Username) throw new ApiError(400, "You can't turn off your own account.");
            if (x.IsOwner && db.Admins.Count(a => a.IsOwner && a.Status == "Active") <= 1) throw new ApiError(400, "Keep at least one active Head Admin.");
            x.Status = "Disabled";
            return new { ok = true };
        }));

        g.MapPost("/admins/{username}/enable", (string username, Council s, ClaimsPrincipal user) => s.Write(db =>
        {
            var me = Owner(db, user);
            var x = Find(db, username);
            if (x.Status != "Disabled") throw new ApiError(400, "This account isn't turned off.");
            x.Status = "Active"; x.ApprovedBy ??= me.Username; x.ApprovedAt ??= DateTime.UtcNow;
            return new { ok = true };
        }));

        g.MapPost("/admins/{username}/role", (string username, RoleReq req, Council s, ClaimsPrincipal user) => s.Write(db =>
        {
            var me = Owner(db, user);
            var x = Find(db, username);
            if (req.Role is not ("Owner" or "Admin")) throw new ApiError(400, "Choose Head Admin or Admin.");
            if (x.IsOwner && req.Role == "Admin" && db.Admins.Count(a => a.IsOwner && a.Status == "Active") <= 1) throw new ApiError(400, "Keep at least one active Head Admin.");
            x.Role = req.Role;
            return new { ok = true };
        }));

        g.MapDelete("/admins/{username}", (string username, Council s, ClaimsPrincipal user) => s.Write(db =>
        {
            var me = Owner(db, user);
            var x = Find(db, username);
            if (x.Username == me.Username) throw new ApiError(400, "You can't remove your own access.");
            if (x.IsOwner && x.Status == "Active" && db.Admins.Count(a => a.IsOwner && a.Status == "Active") <= 1) throw new ApiError(400, "Keep at least one active Head Admin.");
            db.Admins.Remove(x);   // their sign-in stops working on their next click
            ProfileApi.Forget(db, x.Username);
            return new { ok = true };
        }));
    }

    // ---------------- helpers ----------------
    /// <summary>Creates a fresh invitation link and e-mails it. If e-mail isn't set up, the link is returned so the Owner can pass it on.</summary>
    static async Task<IResult> SendInvite(string username, string email, string role, string inviter, Store s, Tokens tokens, Mailer mail, HttpContext ctx)
    {
        var secret = tokens.CreateInvite(username, ctx.Connection.RemoteIpAddress?.ToString());
        var link = $"{ctx.Request.Scheme}://{ctx.Request.Host}/admin/login.html?invite={Uri.EscapeDataString(secret)}&email={Uri.EscapeDataString(email)}#accept";
        var expires = DateTime.UtcNow + Tokens.InviteLife;
        try
        {
            await mail.SendLink(email, "You're invited to be an election admin", "You're invited",
                $"{inviter} invited {email} to be {(role == "Owner" ? "a Head Admin" : "an administrator")} of the STI student election system. Click the button to create your admin account. Only this e-mail address can use this invitation.",
                link, "Create my admin account",
                $"The link works once and expires on {expires.ToLocalTime():MMMM d, yyyy h:mm tt}. Admin pages only open on the server laptop, so open the link there. If you weren't expecting this, ignore this e-mail.");
        }
        catch (ApiError) { return Results.Ok(new { ok = true, emailed = false, link, expiresAt = expires }); }
        return Results.Ok(new { ok = true, emailed = mail.Configured, link = mail.Configured ? null : link, expiresAt = expires });
    }

    static Admin? FindLogin(Db db, string id) =>
        db.Admins.FirstOrDefault(a => a.Email == id) ?? db.Admins.FirstOrDefault(a => a.Username.Equals(id, StringComparison.OrdinalIgnoreCase));

    public static Admin Me(Db db, ClaimsPrincipal user) =>
        db.Admins.FirstOrDefault(x => x.Username.Equals(user.Identity!.Name, StringComparison.OrdinalIgnoreCase) && x.Status == "Active")
        ?? throw new ApiError(401, "Your session has ended. Please sign in again.");

    static Admin Owner(Db db, ClaimsPrincipal user)
    {
        var me = Me(db, user);
        if (!me.IsOwner) throw new ApiError(403, "Only a Head Admin can manage administrators.");
        return me;
    }

    static Admin Find(Db db, string username) =>
        db.Admins.FirstOrDefault(a => a.Username.Equals(username, StringComparison.OrdinalIgnoreCase)) ?? throw new ApiError(404, "Admin not found.");

    /// <summary>A username the admin chose: 3–30 lower-case letters, numbers, dots, dashes or underscores, not used by anyone else.
    /// No "@", so it can never be mistaken for an e-mail on the sign-in page.</summary>
    public static string CheckUsername(Db db, string? value, string self)
    {
        var u = (value ?? "").Trim().ToLowerInvariant();
        if (!System.Text.RegularExpressions.Regex.IsMatch(u, @"^[a-z0-9][a-z0-9._-]{2,29}$"))
            throw new ApiError(400, "Use 3–30 letters, numbers, dots, dashes or underscores for the username, starting with a letter or number.");
        if (db.Admins.Any(a => !a.Username.Equals(self, StringComparison.OrdinalIgnoreCase) && a.Username.Equals(u, StringComparison.OrdinalIgnoreCase)))
            throw new ApiError(409, "That username is taken. Try another one.");
        return u;
    }

    /// <summary>Changes a username everywhere it is stored: the account, "approved by" on other accounts, and the profile.</summary>
    public static void Rename(Store s, string from, string to)
    {
        if (from.Equals(to, StringComparison.Ordinal)) return;
        s.RenameAdmin(from, to);
        s.Write(db =>
        {
            foreach (var x in db.Admins.Where(x => x.ApprovedBy != null && x.ApprovedBy.Equals(from, StringComparison.OrdinalIgnoreCase))) x.ApprovedBy = to;
            if (db.Settings.Remove(ProfileApi.Key(from), out var p)) db.Settings[ProfileApi.Key(to)] = p;
            return 0;
        });
    }

    /// <summary>A short unique username from the e-mail (max 50 characters), e.g. juan.delacruz, juan.delacruz2.</summary>
    static string NewUsername(Db db, string email)
    {
        var b = new string(email.Split('@')[0].Where(c => char.IsLetterOrDigit(c) || c is '.' or '_' or '-').ToArray());
        if (b.Length == 0) b = "admin";
        if (b.Length > 44) b = b[..44];
        var u = b; int n = 2;
        while (db.Admins.Any(a => a.Username.Equals(u, StringComparison.OrdinalIgnoreCase))) u = b + n++;
        return u;
    }
}
