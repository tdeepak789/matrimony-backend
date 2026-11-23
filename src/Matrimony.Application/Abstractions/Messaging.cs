namespace Matrimony.Application.Abstractions;

/// <summary>Delivers one email. Called by the outbox worker, never directly from request handling.</summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken ct);
}

/// <summary>Delivers one SMS through a gateway. Provider is swappable (console in development).</summary>
public interface ISmsSender
{
    Task SendAsync(string toE164, string body, CancellationToken ct);
}
