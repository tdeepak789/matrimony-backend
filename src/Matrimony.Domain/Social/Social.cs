namespace Matrimony.Domain.Social;

public enum InterestStatus
{
    Pending = 1,
    Accepted = 2,
    Declined = 3,

    /// <summary>The sender took a pending interest back. The sender may send again later.</summary>
    Withdrawn = 4,

    /// <summary>Either member ended an accepted interest.</summary>
    Revoked = 5,
}

/// <summary>An expression of interest from one member to another. One row per sender/receiver pair.</summary>
public class Interest
{
    public Guid Id { get; set; }
    public Guid SenderId { get; set; }
    public Guid ReceiverId { get; set; }
    public InterestStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Who made the last change (the receiver on accept/decline, either member on revoke).</summary>
    public Guid? UpdatedById { get; set; }
}

/// <summary>A profile the member starred to look at later. Private to the member.</summary>
public class ShortlistEntry
{
    public Guid UserId { get; set; }
    public Guid TargetUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Blocking hides both members from each other everywhere (search, profiles, interests, shortlists).</summary>
public class Block
{
    public Guid BlockerId { get; set; }
    public Guid BlockedId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public enum ReportReason { FakeProfile = 1, Inappropriate = 2, Harassment = 3, AlreadyMarried = 4, Scam = 5, Other = 6 }

public enum ReportStatus { Open = 1, Reviewed = 2, Dismissed = 3 }

/// <summary>A member's report about another profile, reviewed by staff (support screens in slice 6).</summary>
public class ProfileReport
{
    public Guid Id { get; set; }
    public Guid ReporterId { get; set; }
    public Guid ReportedId { get; set; }
    public ReportReason Reason { get; set; }
    public string? Details { get; set; }
    public ReportStatus Status { get; set; } = ReportStatus.Open;
    public DateTimeOffset CreatedAt { get; set; }
    public Guid? ReviewedById { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }

    /// <summary>Staff note, visible to staff only.</summary>
    public string? StaffNote { get; set; }
}
