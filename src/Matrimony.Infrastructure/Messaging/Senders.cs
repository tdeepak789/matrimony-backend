using System.Net;
using System.Net.Mail;
using Matrimony.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Matrimony.Infrastructure.Messaging;

public sealed class EmailOptions
{
    public const string SectionName = "Email";
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1025;
    public bool UseSsl { get; set; }
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string FromAddress { get; set; } = "no-reply@shubhvivah.local";
    public string FromName { get; set; } = "Shubh Vivah";
}

/// <summary>SMTP delivery. Local development points it at Mailpit; production swaps in a managed email provider.</summary>
public sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        var o = options.Value;
        using var client = new SmtpClient(o.Host, o.Port) { EnableSsl = o.UseSsl };
        if (!string.IsNullOrEmpty(o.Username)) client.Credentials = new NetworkCredential(o.Username, o.Password);
        using var message = new MailMessage(new MailAddress(o.FromAddress, o.FromName), new MailAddress(to)) { Subject = subject, Body = body };
        await client.SendMailAsync(message, ct);
    }
}

/// <summary>Development SMS "gateway": writes the message to the log instead of sending it.</summary>
public sealed class ConsoleSmsSender(ILogger<ConsoleSmsSender> log) : ISmsSender
{
    public Task SendAsync(string toE164, string body, CancellationToken ct)
    {
        log.LogInformation("SMS to {To}: {Body}", toE164, body);
        return Task.CompletedTask;
    }
}
