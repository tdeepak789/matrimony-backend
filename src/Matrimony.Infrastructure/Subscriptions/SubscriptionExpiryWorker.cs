using Matrimony.Domain.Audit;
using Matrimony.Domain.Messaging;
using Matrimony.Domain.Subscriptions;
using Matrimony.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Matrimony.Infrastructure.Subscriptions;

/// <summary>
/// Hourly: emails members whose plan ends within 7 days, and records plans that have ended. The plan itself
/// stops applying at its expiry time regardless (see <see cref="PlanResolver"/>); this worker only notifies.
/// </summary>
public sealed class SubscriptionExpiryWorker(IServiceScopeFactory scopes, TimeProvider time, ILogger<SubscriptionExpiryWorker> log) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);
    private static readonly TimeSpan RemindBefore = TimeSpan.FromDays(7);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Small delay so start-up (migrations, seeding) finishes first.
        await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Subscription expiry check failed");
            }
            await Task.Delay(Interval, stoppingToken);
        }
    }

    public async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = time.GetUtcNow();
        var plans = await db.Plans.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.Name, ct);
        var defaultName = await db.Plans.AsNoTracking().Where(p => p.IsDefault).Select(p => p.Name).FirstOrDefaultAsync(ct) ?? "the free plan";

        var soon = await db.MemberSubscriptions
            .Where(s => s.ExpiresAt != null && s.ExpiresAt > now && s.ExpiresAt <= now + RemindBefore && s.ReminderSentAt == null)
            .Take(500).ToListAsync(ct);
        foreach (var s in soon)
        {
            await EmailAsync(db, s.UserId, $"Your {plans.GetValueOrDefault(s.PlanId, "plan")} plan ends soon",
                $"Your {plans.GetValueOrDefault(s.PlanId, "plan")} plan ends on {s.ExpiresAt:d MMM yyyy}. To continue, send an upgrade request from My plan.", now, ct);
            s.ReminderSentAt = now;
        }

        var ended = await db.MemberSubscriptions
            .Where(s => s.ExpiresAt != null && s.ExpiresAt <= now && s.ExpiryHandledAt == null)
            .Take(500).ToListAsync(ct);
        foreach (var s in ended)
        {
            await EmailAsync(db, s.UserId, $"Your {plans.GetValueOrDefault(s.PlanId, "plan")} plan has ended",
                $"Your {plans.GetValueOrDefault(s.PlanId, "plan")} plan ended on {s.ExpiresAt:d MMM yyyy}. You are now on {defaultName}. You can request an upgrade any time from My plan.", now, ct);
            db.AuditLogs.Add(new AuditLog { Id = Guid.CreateVersion7(), ActorUserId = s.UserId, Action = "subscription.expired", Details = $"user {s.UserId} plan {s.PlanId}", CreatedAt = now });
            s.ExpiryHandledAt = now;
        }

        if (soon.Count + ended.Count > 0)
        {
            await db.SaveChangesAsync(ct);
            log.LogInformation("Subscription expiry: {Reminders} reminders, {Ended} ended", soon.Count, ended.Count);
        }
    }

    private static async Task EmailAsync(AppDbContext db, Guid userId, string subject, string body, DateTimeOffset now, CancellationToken ct)
    {
        var email = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync(ct);
        if (string.IsNullOrEmpty(email)) return;
        db.Outbox.Add(new OutboxMessage { Id = Guid.CreateVersion7(), Channel = OutboxChannel.Email, To = email, Subject = subject, Body = body, CreatedAt = now });
    }
}

/// <summary>Creates the three starting plans once (Base is the default; Pro is hidden).</summary>
public static class PlanSeeder
{
    public static async Task SeedAsync(AppDbContext db, TimeProvider time, CancellationToken ct = default)
    {
        if (await db.Plans.AnyAsync(ct)) return;
        var now = time.GetUtcNow();
        db.Plans.AddRange(
            new Plan
            {
                Id = Guid.CreateVersion7(), Code = "base", Name = "Base", DisplayOrder = 10, IsDefault = true, UpdatedAt = now,
                Description = "Browse profiles, send and accept interests.",
                LockedFields = [ProfileFields.Income, ProfileFields.Gothram, ProfileFields.TimeOfBirth, ProfileFields.NativePlace, ProfileFields.WorkPlace, ProfileFields.About],
                PhotoAccess = PlanPhotoAccess.PrimaryOnly, ContactAccess = PlanContactAccess.Never,
            },
            new Plan
            {
                Id = Guid.CreateVersion7(), Code = "super", Name = "Super", DisplayOrder = 20, DurationDays = 90, UpdatedAt = now,
                Description = "Full profiles and all photos. Contact details once an interest is accepted.",
                LockedFields = [ProfileFields.Income],
                PhotoAccess = PlanPhotoAccess.All, ContactAccess = PlanContactAccess.AfterAccepted,
                Features = [PlanFeatures.ShareProfileLink],
            },
            new Plan
            {
                Id = Guid.CreateVersion7(), Code = "pro", Name = "Pro", DisplayOrder = 30, DurationDays = 365, IsHidden = true, UpdatedAt = now,
                Description = "Everything, including contact details of every profile. By invitation.",
                PhotoAccess = PlanPhotoAccess.All, ContactAccess = PlanContactAccess.Always,
                Features = [PlanFeatures.ShareProfileLink],
            });
        await db.SaveChangesAsync(ct);
    }
}
