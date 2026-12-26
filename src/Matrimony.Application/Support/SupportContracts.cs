using System.ComponentModel.DataAnnotations;
using Matrimony.Domain.Support;

namespace Matrimony.Application.Support;

public sealed record CreateTicketRequest(
    TicketCategory Category,
    [Required, StringLength(150, MinimumLength = 3)] string Subject,
    [Required, StringLength(2000, MinimumLength = 3)] string Message,
    [StringLength(20)] string? NewPhone,
    DateOnly? NewDateOfBirth);

public sealed record TicketMessageRequest([Required, StringLength(2000, MinimumLength = 1)] string Body, bool Internal = false);

public sealed record TicketStatusRequest(TicketStatus Status);

public sealed record AssignTicketRequest(Guid? UserId);

public sealed record VerifyPhoneRequest([Required, StringLength(6, MinimumLength = 6)] string Code);

public sealed record TicketMessageItem(Guid Id, bool FromStaff, bool Internal, string AuthorName, string Body, DateTimeOffset CreatedAt);

public sealed record TicketListItem(
    Guid Id,
    TicketCategory Category,
    string Subject,
    TicketStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? MemberName,
    Guid? AssignedToId,
    string? AssignedToName);

public sealed record TicketDetail(
    Guid Id,
    Guid UserId,
    string MemberName,
    string? MemberEmail,
    TicketCategory Category,
    string Subject,
    TicketStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    string? RequestedPhone,
    bool PhoneApproved,
    DateOnly? RequestedDateOfBirth,
    DateOnly? CurrentDateOfBirth,
    Guid? AssignedToId,
    string? AssignedToName,
    IReadOnlyList<TicketMessageItem> Messages);

public interface ISupportService
{
    // member
    Task<IReadOnlyList<TicketListItem>> ListMineAsync(Guid userId, CancellationToken ct);
    Task<TicketDetail> GetMineAsync(Guid userId, Guid ticketId, CancellationToken ct);
    Task<TicketDetail> CreateAsync(Guid userId, CreateTicketRequest request, CancellationToken ct);
    Task<TicketDetail> ReplyAsync(Guid userId, Guid ticketId, TicketMessageRequest request, CancellationToken ct);
    Task<TicketDetail> CloseAsync(Guid userId, Guid ticketId, CancellationToken ct);
    Task SendPhoneCodeAsync(Guid userId, Guid ticketId, CancellationToken ct);
    Task<TicketDetail> VerifyPhoneAsync(Guid userId, Guid ticketId, VerifyPhoneRequest request, CancellationToken ct);

    // staff
    Task<IReadOnlyList<TicketListItem>> QueueAsync(TicketStatus? status, TicketCategory? category, bool mineOnly, Guid staffId, CancellationToken ct);
    Task<TicketDetail> GetForStaffAsync(Guid ticketId, CancellationToken ct);
    Task<TicketDetail> StaffReplyAsync(Guid staffId, Guid ticketId, TicketMessageRequest request, CancellationToken ct);
    Task<TicketDetail> SetStatusAsync(Guid staffId, Guid ticketId, TicketStatus status, CancellationToken ct);
    Task<TicketDetail> AssignAsync(Guid staffId, Guid ticketId, Guid? assignee, CancellationToken ct);
    Task<TicketDetail> ApprovePhoneChangeAsync(Guid staffId, Guid ticketId, CancellationToken ct);
    Task<TicketDetail> ApplyDobChangeAsync(Guid staffId, Guid ticketId, CancellationToken ct);
}
