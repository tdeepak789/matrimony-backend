namespace Matrimony.Domain.Subscriptions;

/// <summary>How many of another member's photos the plan shows (still subject to the owner's photo privacy).</summary>
public enum PlanPhotoAccess { PrimaryOnly = 1, All = 2 }

/// <summary>When the plan shows another member's phone number and email.</summary>
public enum PlanContactAccess { Never = 1, AfterAccepted = 2, Always = 3 }

/// <summary>
/// A subscription plan. Data permissions (locked fields, photos, contact) show as locked to the member;
/// features are switched off by hiding them completely.
/// </summary>
public class Plan
{
    public Guid Id { get; set; }

    /// <summary>Stable code (base, super, pro). Never shown to members.</summary>
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public int DisplayOrder { get; set; }

    /// <summary>Hidden plans (Pro / VVIP) are not offered to members; only admins assign them.</summary>
    public bool IsHidden { get; set; }

    /// <summary>The plan every member has when they have no active paid plan. Exactly one plan is the default.</summary>
    public bool IsDefault { get; set; }

    /// <summary>Suggested length when an admin assigns the plan. Null = no end date.</summary>
    public int? DurationDays { get; set; }

    /// <summary>Profile field keys (see <see cref="ProfileFields"/>) this plan cannot see.</summary>
    public List<string> LockedFields { get; set; } = [];

    public PlanPhotoAccess PhotoAccess { get; set; } = PlanPhotoAccess.PrimaryOnly;
    public PlanContactAccess ContactAccess { get; set; } = PlanContactAccess.Never;

    /// <summary>Enabled feature keys (see <see cref="PlanFeatures"/>).</summary>
    public List<string> Features { get; set; } = [];

    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>A member's assigned plan. When it has expired (or there is no row) the default plan applies.</summary>
public class MemberSubscription
{
    public Guid UserId { get; set; }
    public Guid PlanId { get; set; }
    public DateTimeOffset StartsAt { get; set; }

    /// <summary>Null = until an admin changes it.</summary>
    public DateTimeOffset? ExpiresAt { get; set; }
    public Guid AssignedById { get; set; }

    /// <summary>When the "expires soon" email went out (once per assignment).</summary>
    public DateTimeOffset? ReminderSentAt { get; set; }

    /// <summary>When the expiry was processed (email sent, audit written).</summary>
    public DateTimeOffset? ExpiryHandledAt { get; set; }
}

public enum UpgradeRequestStatus { Open = 1, Approved = 2, Rejected = 3, Cancelled = 4 }

/// <summary>A member asking to move to another plan. There is no online payment yet: staff approve by hand.</summary>
public class UpgradeRequest
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid PlanId { get; set; }
    public string? Message { get; set; }
    public UpgradeRequestStatus Status { get; set; } = UpgradeRequestStatus.Open;
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? HandledById { get; set; }
    public DateTimeOffset? HandledAt { get; set; }
    public string? AdminNote { get; set; }
}

/// <summary>
/// An unguessable link to a member's profile. Opening it still needs sign-in, and the viewer only sees what
/// their own plan and the owner's photo privacy allow. One active link per member; creating a new one revokes the old.
/// </summary>
public class ShareLink
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Token { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}

/// <summary>
/// Profile fields a plan can lock. To make a new profile column lockable, add it here and project it in
/// the member directory (one place); the admin screen picks it up automatically.
/// </summary>
public static class ProfileFields
{
    public const string Income = "income";
    public const string Gothram = "gothram";
    public const string TimeOfBirth = "timeOfBirth";
    public const string NativePlace = "nativePlace";
    public const string WorkPlace = "workPlace";
    public const string About = "about";
    public const string Education = "education";
    public const string OccupationType = "occupationType";
    public const string Occupation = "occupation";
    public const string Diet = "diet";
    public const string Height = "height";

    public static readonly IReadOnlyList<(string Key, string Label)> All =
    [
        (Income, "Income"), (Gothram, "Gothram"), (TimeOfBirth, "Time of birth"), (NativePlace, "Native place"),
        (WorkPlace, "Work place"), (About, "About me"), (Education, "Education"), (OccupationType, "Occupation type"),
        (Occupation, "Occupation"), (Diet, "Food habit"), (Height, "Height"),
    ];

    public static bool IsKnown(string key) => All.Any(f => f.Key == key);
}

/// <summary>Plan features. Off = the option is hidden from the member, not shown as locked.</summary>
public static class PlanFeatures
{
    /// <summary>No switches at the moment (profile sharing is open to every member); add (key, label) pairs here for new ones.</summary>
    public static readonly IReadOnlyList<(string Key, string Label)> All = [];

    public static bool IsKnown(string key) => All.Any(f => f.Key == key);
}
