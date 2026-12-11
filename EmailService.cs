using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace EventPlatform.Services;

public class EmailService
{
    private readonly IConfiguration _config;
    private readonly ILogger<EmailService> _log;

    public EmailService(IConfiguration config, ILogger<EmailService> log)
    {
        _config = config;
        _log = log;
    }

    /// <summary>Fire-and-forget so a slow/broken mail server never blocks or fails a registration.</summary>
    public void Queue(string to, string subject, string htmlBody)
    {
        _ = Task.Run(() => SendAsync(to, subject, htmlBody));
    }

    private async Task SendAsync(string to, string subject, string htmlBody)
    {
        var host = _config["Smtp:Host"];
        if (string.IsNullOrWhiteSpace(host))
        {
            _log.LogInformation("SMTP not configured. Would have emailed {To}: {Subject}", to, subject);
            return;
        }

        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(_config["Smtp:FromName"] ?? "EventPlatform", _config["Smtp:FromEmail"] ?? "no-reply@eventplatform.local"));
            message.To.Add(MailboxAddress.Parse(to));
            message.Subject = subject;
            message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

            var port = int.TryParse(_config["Smtp:Port"], out var p) ? p : 587;
            using var client = new SmtpClient();
            await client.ConnectAsync(host, port, SecureSocketOptions.Auto);
            var user = _config["Smtp:User"];
            if (!string.IsNullOrEmpty(user))
                await client.AuthenticateAsync(user, _config["Smtp:Password"]);
            await client.SendAsync(message);
            await client.DisconnectAsync(true);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Failed to send email to {To}", to);
        }
    }
}
