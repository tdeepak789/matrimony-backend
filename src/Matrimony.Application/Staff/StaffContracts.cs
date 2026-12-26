using System.ComponentModel.DataAnnotations;
using Matrimony.Application.Discovery;
using Matrimony.Application.Profiles;
using Matrimony.Domain.Members;
using Matrimony.Domain.Social;

namespace Matrimony.Application.Staff;

// ---------- permissions and staff accounts (Admin only) ----------

public sealed record PermissionItem(string Key, string Label, string Hint, bool Enabled);

public sealed record UpdatePermissionsRequest([Required] IReadOnlyList<string> Enabled);

public sealed record StaffMember(Guid UserId, string Email, string? Phone, string Role, bool Suspended, DateTimeOffset CreatedAt);

public sealed record CreateManagerRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(20, MinimumLength = 8)] string Phone,
    [Required, StringLength(128, MinimumLength = 8)] string Password);

public interface IPermissionService
{
    /// <summary>Admins can do everything; Managers need the permission switched on.</summary>
    Task<bool> HasAsync(IReadOnlyCollection<string> roles, string permission, CancellationToken ct);

    /// <summary>The permissions the signed-in staff member has (all of them for an Admin).</summary>
    Task<IReadOnlyList<string>> MineAsync(IReadOnlyCollection<string> roles, CancellationToken ct);

    Task<IReadOnlyList<PermissionItem>> ListAsync(CancellationToken ct);
    Task<IReadOnlyList<PermissionItem>> UpdateAsync(Guid actorId, UpdatePermissionsRequest request, CancellationToken ct);
}

public interface IStaffAccountService
{
    Task<IReadOnlyList<StaffMember>> ListAsync(CancellationToken ct);
    Task<StaffMember> CreateManagerAsync(Guid actorId, CreateManagerRequest request, CancellationToken ct);
    Task SetSuspendedAsync(Guid actorId, Guid userId, bool suspended, CancellationToken ct);
}

// ---------- audit log (Admin only) ----------

public sealed record AuditItem(Guid Id, DateTimeOffset At, string Action, string Details, Guid ActorUserId, string? ActorName);

public sealed record AuditPage(IReadOnlyList<AuditItem> Items, int Total, int Page, int PageSize, IReadOnlyList<string> Actions);

// ---------- member directory ----------

public sealed record DirectoryItem(
    Guid UserId,
    string Name,
    string? Email,
    string? Phone,
    Gender? Gender,
    int? Age,
    string? Caste,
    string PlanName,
    bool IsActive,
    bool Suspended,
    bool ProfileVisible,
    DateTimeOffset CreatedAt);

public sealed record DirectoryPage(IReadOnlyList<DirectoryItem> Items, int Total, int Page, int PageSize);

public sealed record DirectoryReportItem(Guid Id, string ReporterName, ReportReason Reason, string? Details, ReportStatus Status, DateTimeOffset CreatedAt);

public sealed record DirectoryTicketItem(Guid Id, string Subject, string Category, string Status, DateTimeOffset UpdatedAt);

public sealed record InterestSummary(int Sent, int Received, int Accepted);

public sealed record DirectoryDetail(
    MyProfileResponse Profile,
    string? Email,
    string? Phone,
    bool IsActive,
    bool Suspended,
    DateTimeOffset CreatedAt,
    string PlanName,
    DateTimeOffset? PlanExpiresAt,
    IReadOnlyList<ProfilePhotoUrl> Photos,
    InterestSummary Interests,
    IReadOnlyList<DirectoryReportItem> ReportsAgainst,
    IReadOnlyList<DirectoryTicketItem> Tickets);

public sealed record SuspendRequest([StringLength(300)] string? Reason);

public interface IDirectoryService
{
    Task<DirectoryPage> SearchAsync(string? search, Gender? gender, Guid? casteId, Guid? planId, bool? active, bool? profileVisible,
        DateOnly? joinedFrom, DateOnly? joinedTo, int page, int pageSize, CancellationToken ct);

    Task<DirectoryDetail> GetAsync(Guid userId, CancellationToken ct);
    Task SuspendAsync(Guid actorId, Guid userId, string? reason, CancellationToken ct);
    Task ReactivateAsync(Guid actorId, Guid userId, CancellationToken ct);
}

// ---------- reports ----------

public sealed record ReportListItem(
    Guid Id,
    Guid ReporterId,
    string ReporterName,
    Guid ReportedId,
    string ReportedName,
    ReportReason Reason,
    string? Details,
    ReportStatus Status,
    DateTimeOffset CreatedAt,
    string? StaffNote,
    int OtherOpenReportsAgainst);

public sealed record ReviewReportRequest(ReportStatus Status, [StringLength(500)] string? Note, bool SuspendReported = false);

public interface IReportService
{
    Task<IReadOnlyList<ReportListItem>> ListAsync(ReportStatus? status, CancellationToken ct);
    Task<ReportListItem> ReviewAsync(Guid actorId, Guid reportId, ReviewReportRequest request, CancellationToken ct);
}

// ---------- biodata ----------

/// <summary>
/// Everything printed on a biodata card. Never contains the phone number, email or date of birth (age instead).
/// The web app draws it and saves it as a PNG image.
/// </summary>
public sealed record BiodataResponse(
    string FullName,
    Gender? Gender,
    int? Age,
    string? Height,
    string? MaritalStatus,
    string? MotherTongue,
    string? Religion,
    string? Caste,
    string? SubCaste,
    string? Gothram,
    string? Star,
    string? Rasi,
    string? TimeOfBirth,
    string? Education,
    string? Occupation,
    string? Income,
    string? WorkPlace,
    string? NativePlace,
    string? Diet,
    string? About,
    string? PhotoUrl,
    DateTimeOffset GeneratedAt);

public interface IBiodataService
{
    Task<BiodataResponse> ForMemberAsync(Guid userId, CancellationToken ct);

    /// <summary>For staff; each download is recorded in the audit log.</summary>
    Task<BiodataResponse> ForStaffAsync(Guid actorId, Guid memberId, CancellationToken ct);
}

// ---------- audit query ----------

public interface IAuditQueryService
{
    Task<AuditPage> SearchAsync(string? action, Guid? actorId, DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken ct);
}
