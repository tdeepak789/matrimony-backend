namespace Matrimony.Domain.Support;

public enum TicketCategory
{
    PhoneChange = 1,
    DobChange = 2,
    Account = 3,
    ReportProblem = 4,
    Other = 5,
}

public enum TicketStatus
{
    Open = 1,

    /// <summary>Staff replied and are waiting for the member.</summary>
    WaitingOnMember = 2,
    Resolved = 3,
    Closed = 4,
}

/// <summary>
/// A member's support request with a message thread. Phone and date-of-birth changes carry the requested value;
/// staff approve them and the change is applied (phone after the member verifies a code on the new number).
/// </summary>
public class SupportTicket
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public TicketCategory Category { get; set; }
    public string Subject { get; set; } = "";
    public TicketStatus Status { get; set; } = TicketStatus.Open;
    public Guid? AssignedToId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }

    /// <summary>New mobile number (E.164), for <see cref="TicketCategory.PhoneChange"/>.</summary>
    public string? RequestedPhone { get; set; }

    /// <summary>Staff approved the number change; the member can now verify the new number.</summary>
    public DateTimeOffset? PhoneApprovedAt { get; set; }

    /// <summary>New date of birth, for <see cref="TicketCategory.DobChange"/>.</summary>
    public DateOnly? RequestedDob { get; set; }
}

public class TicketMessage
{
    public Guid Id { get; set; }
    public Guid TicketId { get; set; }
    public Guid AuthorId { get; set; }
    public bool FromStaff { get; set; }

    /// <summary>Internal notes are visible to staff only.</summary>
    public bool IsInternal { get; set; }
    public string Body { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
