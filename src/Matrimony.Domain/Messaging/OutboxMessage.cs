namespace Matrimony.Domain.Messaging;

public enum OutboxChannel { Email = 1, Sms = 2 }

public enum OutboxStatus { Pending = 0, Sent = 1, Failed = 2 }

/// <summary>An email or SMS waiting to be delivered by the background worker (with retries).</summary>
public class OutboxMessage
{
    public Guid Id { get; set; }
    public OutboxChannel Channel { get; set; }
    public string To { get; set; } = "";
    public string? Subject { get; set; }
    public string Body { get; set; } = "";
    public OutboxStatus Status { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? NextAttemptAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
}
