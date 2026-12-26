namespace Matrimony.Domain.Security;

public enum OtpPurpose { RegisterPhone = 1, RegisterEmail = 2, PasswordReset = 3, PhoneChange = 4 }

public enum OtpChannel { Sms = 1, Email = 2 }

/// <summary>A one-time code sent to a phone or email. Only a keyed hash of the code is stored.</summary>
public class OtpChallenge
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public OtpPurpose Purpose { get; set; }
    public OtpChannel Channel { get; set; }

    /// <summary>Normalised phone number (E.164) or lower-case email the code was sent to.</summary>
    public string Target { get; set; } = "";

    public string CodeHash { get; set; } = "";
    public int FailedAttempts { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
}
