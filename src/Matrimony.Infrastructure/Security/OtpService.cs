using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Matrimony.Application.Common;
using Matrimony.Domain.Messaging;
using Matrimony.Domain.Security;
using Matrimony.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Matrimony.Infrastructure.Security;

public readonly record struct OtpCheck(OtpPurpose Purpose, OtpChannel Channel, string Target, string Code);

/// <summary>
/// Issues and verifies one-time codes. Only a keyed hash of each code is stored, codes expire,
/// wrong guesses are capped, and sending is rate limited per target to stop SMS/email abuse.
/// </summary>
public sealed class OtpService(AppDbContext db, IOptions<OtpOptions> options, TimeProvider time, ILogger<OtpService> log)
{
    private readonly OtpOptions _o = options.Value;

    public async Task SendAsync(Guid userId, OtpPurpose purpose, OtpChannel channel, string target, CancellationToken ct)
    {
        var now = time.GetUtcNow();

        var recent = await db.OtpChallenges.AsNoTracking()
            .Where(c => c.Target == target && c.CreatedAt > now.AddHours(-24))
            .Select(c => new { c.Purpose, c.Channel, c.CreatedAt })
            .ToListAsync(ct);
        if (recent.Count >= _o.MaxPerTargetPerDay)
            throw new AppException("otp_limit", "Too many codes requested. Please try again tomorrow.", 429);
        if (recent.Any(c => c.Purpose == purpose && c.Channel == channel && c.CreatedAt > now.AddSeconds(-_o.ResendCooldownSeconds)))
            throw new AppException("otp_too_soon", $"Please wait {_o.ResendCooldownSeconds} seconds before requesting another code.", 429);

        // A new code replaces any earlier unused one.
        var open = await db.OtpChallenges
            .Where(c => c.UserId == userId && c.Purpose == purpose && c.Channel == channel && c.ConsumedAt == null)
            .ToListAsync(ct);
        foreach (var c in open) c.ConsumedAt = now;

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        var id = Guid.CreateVersion7();
        db.OtpChallenges.Add(new OtpChallenge
        {
            Id = id, UserId = userId, Purpose = purpose, Channel = channel, Target = target,
            CodeHash = Hash(id, code), CreatedAt = now, ExpiresAt = now.AddMinutes(_o.ExpiryMinutes),
        });

        var minutes = _o.ExpiryMinutes;
        db.Outbox.Add(channel == OtpChannel.Sms
            ? new OutboxMessage
            {
                Id = Guid.CreateVersion7(), Channel = OutboxChannel.Sms, To = target, CreatedAt = now,
                Body = $"{code} is your Shubh Vivah verification code. It expires in {minutes} minutes. Do not share it with anyone.",
            }
            : new OutboxMessage
            {
                Id = Guid.CreateVersion7(), Channel = OutboxChannel.Email, To = target, CreatedAt = now,
                Subject = "Your Shubh Vivah verification code",
                Body = $"Your verification code is {code}.\n\nIt expires in {minutes} minutes. If you did not ask for it, you can ignore this message. Never share this code with anyone.",
            });

        await db.SaveChangesAsync(ct);
        if (_o.LogCodes) log.LogWarning("DEV OTP {Purpose}/{Channel} for {Target}: {Code}", purpose, channel, target, code);
    }

    /// <summary>
    /// Checks every code first and consumes them only if all are right, so one wrong code
    /// does not burn the other. Wrong guesses count against the challenge.
    /// </summary>
    public async Task VerifyAllAsync(Guid userId, IReadOnlyList<OtpCheck> checks, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var matched = new List<OtpChallenge>();
        var failed = false;

        foreach (var check in checks)
        {
            var challenge = await db.OtpChallenges
                .Where(c => c.UserId == userId && c.Purpose == check.Purpose && c.Channel == check.Channel
                         && c.Target == check.Target && c.ConsumedAt == null && c.ExpiresAt > now)
                .OrderByDescending(c => c.CreatedAt)
                .FirstOrDefaultAsync(ct);

            if (challenge is null) { failed = true; continue; }
            if (challenge.FailedAttempts >= _o.MaxFailedAttempts)
                throw new AppException("otp_locked", "Too many wrong attempts. Please request a new code.", 429);

            var expected = Encoding.ASCII.GetBytes(challenge.CodeHash);
            var actual = Encoding.ASCII.GetBytes(Hash(challenge.Id, check.Code));
            if (CryptographicOperations.FixedTimeEquals(expected, actual))
                matched.Add(challenge);
            else
            {
                challenge.FailedAttempts++;
                failed = true;
            }
        }

        if (failed)
        {
            await db.SaveChangesAsync(ct);
            throw new AppException("otp_invalid", "That code is not correct or has expired.", 400);
        }

        foreach (var c in matched) c.ConsumedAt = now;
        await db.SaveChangesAsync(ct);
    }

    private string Hash(Guid challengeId, string code)
    {
        var key = Encoding.UTF8.GetBytes(_o.HmacKey);
        return Convert.ToHexString(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"{challengeId:N}:{code}"))).ToLowerInvariant();
    }
}
