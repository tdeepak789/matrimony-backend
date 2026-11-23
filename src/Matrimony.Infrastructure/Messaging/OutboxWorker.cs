using Matrimony.Application.Abstractions;
using Matrimony.Domain.Messaging;
using Matrimony.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Matrimony.Infrastructure.Messaging;

/// <summary>
/// Delivers queued emails and SMS with retries and back-off. Request handling only writes to the outbox,
/// so a slow or failing provider never blocks sign-up or sign-in.
/// </summary>
public sealed class OutboxWorker(IServiceScopeFactory scopes, TimeProvider time, ILogger<OutboxWorker> log) : BackgroundService
{
    private const int MaxAttempts = 5;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await ProcessBatchAsync(stoppingToken); }
            catch (Exception e) when (e is not OperationCanceledException) { log.LogError(e, "Outbox batch failed"); }
            await Task.Delay(TimeSpan.FromSeconds(2), time, stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task ProcessBatchAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var email = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var sms = scope.ServiceProvider.GetRequiredService<ISmsSender>();
        var now = time.GetUtcNow();

        var batch = await db.Outbox
            .Where(m => m.Status == OutboxStatus.Pending && (m.NextAttemptAt == null || m.NextAttemptAt <= now))
            .OrderBy(m => m.CreatedAt).Take(20).ToListAsync(ct);

        foreach (var m in batch)
        {
            try
            {
                if (m.Channel == OutboxChannel.Email) await email.SendAsync(m.To, m.Subject ?? "", m.Body, ct);
                else await sms.SendAsync(m.To, m.Body, ct);
                m.Status = OutboxStatus.Sent;
                m.SentAt = now;
                m.Body = "[redacted after delivery]"; // codes must not linger in the database
                m.LastError = null;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                m.Attempts++;
                m.LastError = e.Message.Length > 500 ? e.Message[..500] : e.Message;
                if (m.Attempts >= MaxAttempts) { m.Status = OutboxStatus.Failed; m.Body = "[redacted after failure]"; }
                else m.NextAttemptAt = now.AddSeconds(30 * Math.Pow(2, m.Attempts));
                log.LogWarning(e, "Delivery failed for outbox message {Id} (attempt {Attempt})", m.Id, m.Attempts);
            }
        }
        if (batch.Count > 0) await db.SaveChangesAsync(ct);
    }
}
