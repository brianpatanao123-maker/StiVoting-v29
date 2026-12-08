using System.Net;
using System.Net.Mail;

namespace StiVoting.Data;

/// <summary>
/// Sends e-mail through the SMTP server set in appsettings.json → "Email".
/// For Gmail: Host smtp.gmail.com, Port 587, User = the Gmail address,
/// Password = a 16-letter App Password (Google Account → Security → App passwords).
///
/// If no SMTP server is set, messages are saved to App_Data/outbox and the code is shown in the
/// server window instead — fine for testing on the server laptop, not for real use.
/// </summary>
public class Mailer
{
    readonly IConfiguration _cfg;
    readonly AppConfig _app;
    readonly string _outbox;
    public Mailer(IConfiguration cfg, IWebHostEnvironment env, AppConfig app)
    {
        _cfg = cfg.GetSection("Email");
        _app = app;
        _outbox = Path.Combine(env.ContentRootPath, "App_Data", "outbox");
    }

    /// <summary>The SMTP settings in use: Settings → E-mail first, then appsettings.json.</summary>
    public (string host, int port, bool ssl, string user, string? password, string from, string fromName, string source) Current()
    {
        var s = _app.Get<AppConfig.Smtp>(AppConfig.EmailKey);
        if (s != null && !string.IsNullOrWhiteSpace(s.Host))
            return (s.Host, s.Port, s.Ssl, s.User, _app.Unprotect(s.PasswordEnc), string.IsNullOrWhiteSpace(s.From) ? s.User : s.From, s.FromName, "settings");
        return (_cfg["Host"] ?? "", int.TryParse(_cfg["Port"], out var p) ? p : 587, !string.Equals(_cfg["EnableSsl"], "false", StringComparison.OrdinalIgnoreCase),
            _cfg["User"] ?? "", _cfg["Password"], _cfg["From"] ?? _cfg["User"] ?? "", _cfg["FromName"] ?? "STI Student Elections", string.IsNullOrWhiteSpace(_cfg["Host"]) ? "none" : "appsettings");
    }

    public bool Configured => !string.IsNullOrWhiteSpace(Current().host);

    /// <summary>Sends an e-mail with an optional button link (used for admin invitations).</summary>
    public Task SendLink(string to, string subject, string heading, string body, string link, string button, string note)
        => Send(to, subject, heading, body, null, (link, button, note));

    public async Task Send(string to, string subject, string heading, string body, string? code = null, (string url, string button, string note)? link = null, byte[]? qr = null, string? fallback = null)
    {
        var html = Template(heading, body, code, link, qr != null, fallback ?? "If the button doesn't work, copy this link into the browser on the server laptop:");
        if (!Configured)
        {
            Directory.CreateDirectory(_outbox);
            var file = Path.Combine(_outbox, $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.html");
            if (qr != null) html = html.Replace("cid:qr", "data:image/png;base64," + Convert.ToBase64String(qr));
            await File.WriteAllTextAsync(file, $"<!-- To: {WebUtility.HtmlEncode(to)} | Subject: {WebUtility.HtmlEncode(subject)} -->\n{html}");
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"[email] (no SMTP server set) To {to}: {subject}{(code != null ? $"  CODE: {code}" : "")}{(link != null ? $"  LINK: {link.Value.url}" : "")}");
            Console.ResetColor();
            return;
        }
        var c = Current();
        using var msg = new MailMessage
        {
            From = new MailAddress(c.from, string.IsNullOrWhiteSpace(c.fromName) ? "STI Student Elections" : c.fromName),
            Subject = subject,
            Body = html,
            IsBodyHtml = true,
        };
        msg.To.Add(new MailAddress(to));
        if (qr != null)
        {
            // The QR picture travels inside the e-mail (cid:qr), so it shows without loading anything from the internet.
            var view = AlternateView.CreateAlternateViewFromString(html, null, "text/html");
            view.LinkedResources.Add(new LinkedResource(new MemoryStream(qr), "image/png") { ContentId = "qr" });
            msg.AlternateViews.Add(view);
        }
        using var smtp = new SmtpClient(c.host, c.port)
        {
            EnableSsl = c.ssl,
            Credentials = new NetworkCredential(c.user, c.password),
            Timeout = 15000,
        };
        try { await smtp.SendMailAsync(msg); }
        catch (Exception ex)
        {
            Console.WriteLine($"[email] Couldn't send to {to}: {ex.Message}");
            LastError = ex.InnerException?.Message ?? ex.Message;
            throw new ApiError(502, "The e-mail couldn't be sent. Check Settings → E-mail settings and the internet connection.");
        }
    }

    public string? LastError { get; private set; }

    static string Template(string heading, string body, string? code, (string url, string button, string note)? link, bool qr, string fallback) => $@"<!doctype html><html><body style=""margin:0;background:#f3f5f7;font-family:Helvetica,Arial,sans-serif;color:#1d2733"">
<table width=""100%"" cellpadding=""0"" cellspacing=""0""><tr><td align=""center"" style=""padding:28px 12px"">
<table width=""520"" cellpadding=""0"" cellspacing=""0"" style=""background:#fff;border-radius:10px;overflow:hidden;border:1px solid #d8dee6"">
<tr><td style=""background:#0072bc;color:#fff;padding:18px 24px;border-bottom:6px solid #fff200;font-size:18px;font-weight:bold"">STI Student Elections</td></tr>
<tr><td style=""padding:24px""><h2 style=""margin:0 0 12px;font-size:20px"">{WebUtility.HtmlEncode(heading)}</h2>
<p style=""margin:0 0 16px;line-height:1.5"">{WebUtility.HtmlEncode(body)}</p>
{(code == null ? "" : $@"<div style=""font-size:32px;letter-spacing:8px;font-weight:bold;background:#fffbd6;border:1px solid #fcaf17;border-radius:8px;padding:14px;text-align:center"">{code}</div>
<p style=""color:#56616e;font-size:13px;margin:16px 0 0"">The code works once and expires in 15 minutes. If you didn't ask for it, ignore this e-mail; nothing changes.</p>")}
{(link == null ? "" : $@"<p style=""margin:8px 0 20px""><a href=""{WebUtility.HtmlEncode(link.Value.url)}"" style=""display:inline-block;background:#0072bc;color:#fff;text-decoration:none;font-weight:bold;padding:13px 22px;border-radius:8px"">{WebUtility.HtmlEncode(link.Value.button)}</a></p>
<p style=""color:#56616e;font-size:13px;margin:0 0 8px;line-height:1.5"">{WebUtility.HtmlEncode(link.Value.note)}</p>
{(qr ? @"<p style=""margin:4px 0 8px;font-weight:bold"">Or scan this with your phone camera:</p><p style=""margin:0 0 16px""><img src=""cid:qr"" width=""180"" height=""180"" alt=""QR code of your voting link"" style=""border:1px solid #d8dee6;border-radius:8px""></p>" : "")}
<p style=""color:#56616e;font-size:12px;margin:0;word-break:break-all"">{WebUtility.HtmlEncode(fallback)}<br>{WebUtility.HtmlEncode(link.Value.url)}</p>")}
</td></tr></table></td></tr></table></body></html>";
}
