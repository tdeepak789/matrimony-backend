using Matrimony.Application.Common;
using Matrimony.Application.Staff;
using Matrimony.Domain.Audit;
using Matrimony.Domain.Staff;
using Matrimony.Infrastructure.Identity;
using Matrimony.Infrastructure.Persistence;
using Matrimony.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Matrimony.Infrastructure.Staff;

/// <summary>Manager permission switches. Admins always pass; Managers need the switch on. Cached for a minute.</summary>
public sealed class PermissionService(AppDbContext db, IMemoryCache cache, TimeProvider time) : IPermissionService
{
    private const string CacheKey = "staff:permissions";

    private async Task<Dictionary<string, bool>> LoadAsync(CancellationToken ct)
        => (await cache.GetOrCreateAsync(CacheKey, async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1);
            return await db.ManagerPermissions.AsNoTracking().ToDictionaryAsync(p => p.Permission, p => p.Enabled, ct);
        }))!;

    public async Task<bool> HasAsync(IReadOnlyCollection<string> roles, string permission, CancellationToken ct)
    {
        if (roles.Contains(Roles.Admin)) return true;
        if (!roles.Contains(Roles.Manager)) return false;
        return (await LoadAsync(ct)).GetValueOrDefault(permission);
    }

    public async Task<IReadOnlyList<string>> MineAsync(IReadOnlyCollection<string> roles, CancellationToken ct)
    {
        if (roles.Contains(Roles.Admin)) return StaffPermissions.All.Select(p => p.Key).ToList();
        if (!roles.Contains(Roles.Manager)) return [];
        var on = await LoadAsync(ct);
        return StaffPermissions.All.Where(p => on.GetValueOrDefault(p.Key)).Select(p => p.Key).ToList();
    }

    public async Task<IReadOnlyList<PermissionItem>> ListAsync(CancellationToken ct)
    {
        var on = await db.ManagerPermissions.AsNoTracking().ToDictionaryAsync(p => p.Permission, p => p.Enabled, ct);
        return StaffPermissions.All.Select(p => new PermissionItem(p.Key, p.Label, p.Hint, on.GetValueOrDefault(p.Key, p.OnByDefault))).ToList();
    }

    public async Task<IReadOnlyList<PermissionItem>> UpdateAsync(Guid actorId, UpdatePermissionsRequest request, CancellationToken ct)
    {
        var unknown = request.Enabled.FirstOrDefault(k => !StaffPermissions.IsKnown(k));
        if (unknown is not null) throw new AppException("invalid_permission", $"Unknown permission '{unknown}'.");

        var enabled = request.Enabled.ToHashSet();
        var rows = await db.ManagerPermissions.ToDictionaryAsync(p => p.Permission, ct);
        var now = time.GetUtcNow();
        var changes = new List<string>();
        foreach (var (key, _, _, _) in StaffPermissions.All)
        {
            var want = enabled.Contains(key);
            if (!rows.TryGetValue(key, out var row))
            {
                db.ManagerPermissions.Add(new ManagerPermission { Permission = key, Enabled = want, UpdatedAt = now });
                changes.Add($"{key}={want}");
            }
            else if (row.Enabled != want)
            {
                row.Enabled = want;
                row.UpdatedAt = now;
                changes.Add($"{key}={want}");
            }
        }
        if (changes.Count > 0)
            db.AuditLogs.Add(new AuditLog { Id = Guid.CreateVersion7(), ActorUserId = actorId, Action = "permissions.update", Details = string.Join(", ", changes), CreatedAt = now });
        await db.SaveChangesAsync(ct);
        cache.Remove(CacheKey);
        return await ListAsync(ct);
    }

    /// <summary>Creates a row for every known permission that has none yet (with its default). Safe on every start.</summary>
    public static async Task SeedAsync(AppDbContext db, TimeProvider time, CancellationToken ct = default)
    {
        var existing = await db.ManagerPermissions.Select(p => p.Permission).ToListAsync(ct);
        var now = time.GetUtcNow();
        foreach (var p in StaffPermissions.All.Where(p => !existing.Contains(p.Key)))
            db.ManagerPermissions.Add(new ManagerPermission { Permission = p.Key, Enabled = p.OnByDefault, UpdatedAt = now });
        await db.SaveChangesAsync(ct);
    }
}

/// <summary>Staff accounts: list, create Managers, suspend and restore them. Admins are only created from configuration.</summary>
public sealed class StaffAccountService(UserManager<AppUser> users, AppDbContext db, TimeProvider time) : IStaffAccountService
{
    public async Task<IReadOnlyList<StaffMember>> ListAsync(CancellationToken ct)
    {
        var rows = await (from ur in db.UserRoles.AsNoTracking()
                          join r in db.Roles.AsNoTracking() on ur.RoleId equals r.Id
                          join u in db.Users.AsNoTracking() on ur.UserId equals u.Id
                          where r.Name == Roles.Admin || r.Name == Roles.Manager
                          orderby r.Name, u.CreatedAt
                          select new { u.Id, u.Email, u.PhoneNumber, Role = r.Name!, u.SuspendedAt, u.CreatedAt }).ToListAsync(ct);
        return rows.Select(x => new StaffMember(x.Id, x.Email ?? "", x.PhoneNumber, x.Role, x.SuspendedAt is not null, x.CreatedAt)).ToList();
    }

    public async Task<StaffMember> CreateManagerAsync(Guid actorId, CreateManagerRequest request, CancellationToken ct)
    {
        var phone = PhoneNumbers.Normalize(request.Phone) ?? throw new AppException("invalid_phone", "Enter a valid mobile number.");
        var email = request.Email.Trim().ToLowerInvariant();
        if (await users.FindByEmailAsync(email) is not null || await db.VerifiedOwnerAsync(phone, ct) is not null)
            throw new AppException("account_exists", "An account with this email or mobile number already exists.", 409);

        var user = new AppUser
        {
            Id = Guid.CreateVersion7(), UserName = email, PhoneNumber = phone, PhoneNumberConfirmed = true,
            Email = email, EmailConfirmed = true, CreatedAt = time.GetUtcNow(),
        };
        var created = await users.CreateAsync(user, request.Password);
        if (!created.Succeeded) throw new AppException("invalid_password", created.Errors.First().Description);
        await users.AddToRoleAsync(user, Roles.Manager);

        db.AuditLogs.Add(new AuditLog { Id = Guid.CreateVersion7(), ActorUserId = actorId, Action = "staff.create_manager", Details = $"manager {user.Id} ({email})", CreatedAt = time.GetUtcNow() });
        await db.SaveChangesAsync(ct);
        return new StaffMember(user.Id, email, phone, Roles.Manager, false, user.CreatedAt);
    }

    public async Task SetSuspendedAsync(Guid actorId, Guid userId, bool suspended, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new AppException("not_found", "Account not found.", 404);
        if (userId == actorId) throw new AppException("invalid_target", "You cannot suspend your own account.");
        if (!await users.IsInRoleAsync(user, Roles.Manager)) throw new AppException("invalid_target", "Only Manager accounts can be suspended here.");

        var now = time.GetUtcNow();
        user.SuspendedAt = suspended ? now : null;
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded) throw new AppException("update_failed", result.Errors.First().Description);
        if (suspended)
            await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);

        db.AuditLogs.Add(new AuditLog { Id = Guid.CreateVersion7(), ActorUserId = actorId, Action = suspended ? "staff.suspend" : "staff.restore", Details = $"manager {userId}", CreatedAt = now });
        await db.SaveChangesAsync(ct);
    }
}

public sealed class AuditQueryService(AppDbContext db) : IAuditQueryService
{
    public async Task<AuditPage> SearchAsync(string? action, Guid? actorId, DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken ct)
    {
        var q = db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(action)) q = q.Where(a => a.Action == action);
        if (actorId is not null) q = q.Where(a => a.ActorUserId == actorId);
        if (from is { } f) { var start = new DateTimeOffset(f.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero); q = q.Where(a => a.CreatedAt >= start); }
        if (to is { } t) { var end = new DateTimeOffset(t.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero); q = q.Where(a => a.CreatedAt < end); }

        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(a => a.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var actorIds = rows.Select(r => r.ActorUserId).Distinct().ToList();
        var names = await (from u in db.Users.AsNoTracking()
                           join p in db.MemberProfiles.AsNoTracking() on u.Id equals p.UserId into ps
                           from p in ps.DefaultIfEmpty()
                           where actorIds.Contains(u.Id)
                           select new { u.Id, u.Email, p.FirstName, p.LastName }).ToDictionaryAsync(x => x.Id, ct);
        string? Name(Guid id) => names.TryGetValue(id, out var n) ? (string.IsNullOrWhiteSpace(n.FirstName) ? n.Email : $"{n.FirstName} {n.LastName}".Trim()) : null;

        var actions = await db.AuditLogs.AsNoTracking().Select(a => a.Action).Distinct().OrderBy(a => a).ToListAsync(ct);
        return new AuditPage(rows.Select(r => new AuditItem(r.Id, r.CreatedAt, r.Action, r.Details, r.ActorUserId, Name(r.ActorUserId))).ToList(), total, page, pageSize, actions);
    }
}
