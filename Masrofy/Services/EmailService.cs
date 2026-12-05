using System.Net;
using System.Net.Mail;

namespace Masrofy.Services;

public class EmailService(IConfiguration cfg, ILogger<EmailService> log)
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(cfg["Smtp:Host"]);

    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct)
    {
        if (!IsConfigured)
        {
            log.LogWarning("SMTP is not configured — email to {To} was not sent (subject: {Subject}).", to, subject);
            return;
        }
        var host = cfg["Smtp:Host"]!;
        var port = cfg.GetValue("Smtp:Port", 587);
        var from = cfg["Smtp:From"] ?? "no-reply@masrofy.local";
        using var client = new SmtpClient(host, port);
        client.EnableSsl = cfg.GetValue("Smtp:EnableSsl", true);
        var user = cfg["Smtp:User"];
        if (!string.IsNullOrEmpty(user))
            client.Credentials = new NetworkCredential(user, cfg["Smtp:Password"]);
        using var msg = new MailMessage(from, to)
        {
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true
        };
        await client.SendMailAsync(msg);
    }
}
