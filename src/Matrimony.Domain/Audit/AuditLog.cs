namespace Matrimony.Domain.Audit;

/// <summary>Append-only record of staff actions (list changes, role changes, biodata downloads...).</summary>
public class AuditLog
{
    public Guid Id { get; set; }
    public Guid ActorUserId { get; set; }
    public string Action { get; set; } = "";
    public string Details { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
