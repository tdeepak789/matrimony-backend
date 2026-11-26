using Matrimony.Application.Common;
using Matrimony.Application.Metadata;
using Matrimony.Domain.Audit;
using Matrimony.Domain.Metadata;
using Matrimony.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Matrimony.Infrastructure.Metadata;

public sealed class MetadataService(AppDbContext db, IMemoryCache cache, TimeProvider time) : IMetadataService
{
    private const string BundleKey = "metadata:bundle";

    // ---------- public reads ----------

    public async Task<MetadataBundle> GetBundleAsync(CancellationToken ct)
        => (await cache.GetOrCreateAsync(BundleKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            return await BuildBundleAsync(ct);
        }))!;

    public async Task<IReadOnlyList<MetadataItem>> GetOptionsAsync(MetadataCategory category, Guid? parentId, string? search, CancellationToken ct)
    {
        var q = db.MetadataOptions.AsNoTracking().Where(o => o.Category == category && o.IsActive);
        if (MetadataHierarchy.ParentOf(category) is not null) q = q.Where(o => o.ParentId == parentId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToUpperInvariant();
            q = q.Where(o => o.NormalizedName.Contains(s));
        }
        return await q.OrderBy(o => o.DisplayOrder).ThenBy(o => o.Name).Take(500)
            .Select(o => new MetadataItem(o.Id, o.Name, o.Code)).ToListAsync(ct);
    }

    // ---------- admin ----------

    public async Task<IReadOnlyList<AdminMetadataItem>> AdminListAsync(MetadataCategory category, Guid? parentId, string? search, CancellationToken ct)
    {
        var q = db.MetadataOptions.AsNoTracking().Where(o => o.Category == category);
        if (MetadataHierarchy.ParentOf(category) is not null) q = q.Where(o => o.ParentId == parentId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToUpperInvariant();
            q = q.Where(o => o.NormalizedName.Contains(s));
        }
        var items = await q.OrderBy(o => o.DisplayOrder).ThenBy(o => o.Name).Take(1000).ToListAsync(ct);
        var ids = items.Select(i => i.Id).ToList();

        var children = await db.MetadataOptions.AsNoTracking()
            .Where(o => o.ParentId != null && ids.Contains(o.ParentId.Value))
            .GroupBy(o => o.ParentId!.Value).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var usage = await UsageAsync(category, ids, ct);

        return items.Select(o => ToAdmin(o, children.GetValueOrDefault(o.Id), usage.GetValueOrDefault(o.Id))).ToList();
    }

    public async Task<AdminMetadataItem> CreateAsync(Guid actorUserId, CreateMetadataRequest request, CancellationToken ct)
    {
        if (MetadataHierarchy.IsLocked(request.Category))
            throw new AppException("locked_list", "This list is fixed and cannot be changed.");

        var expectedParent = MetadataHierarchy.ParentOf(request.Category);
        if (expectedParent is null && request.ParentId is not null)
            throw new AppException("invalid_parent", "This list has no parent.");
        if (expectedParent is not null)
        {
            var parent = request.ParentId is null ? null : await db.MetadataOptions.FindAsync([request.ParentId.Value], ct);
            if (parent is null || parent.Category != expectedParent)
                throw new AppException("invalid_parent", $"Choose a {expectedParent} first.");
        }

        var name = Clean(request.Name);
        await EnsureUniqueAsync(request.Category, request.ParentId, name, exceptId: null, ct);

        var order = await db.MetadataOptions.Where(o => o.Category == request.Category && o.ParentId == request.ParentId)
            .Select(o => (int?)o.DisplayOrder).MaxAsync(ct) ?? 0;
        var option = new MetadataOption
        {
            Id = Guid.CreateVersion7(),
            Category = request.Category,
            Name = name,
            NormalizedName = name.ToUpperInvariant(),
            Code = string.IsNullOrWhiteSpace(request.Code) ? null : request.Code.Trim().ToUpperInvariant(),
            ParentId = request.ParentId,
            DisplayOrder = order + 10,
            CreatedAt = time.GetUtcNow(),
        };
        db.MetadataOptions.Add(option);
        Audit(actorUserId, "metadata.create", $"{option.Category}: {option.Name}");
        await db.SaveChangesAsync(ct);
        cache.Remove(BundleKey);
        return ToAdmin(option, 0, 0);
    }

    public async Task<AdminMetadataItem> UpdateAsync(Guid actorUserId, Guid id, UpdateMetadataRequest request, CancellationToken ct)
    {
        var option = await db.MetadataOptions.FindAsync([id], ct) ?? throw new AppException("not_found", "Value not found.", 404);
        if (MetadataHierarchy.IsLocked(option.Category))
            throw new AppException("locked_list", "This list is fixed and cannot be changed.");

        var name = Clean(request.Name);
        await EnsureUniqueAsync(option.Category, option.ParentId, name, exceptId: id, ct);

        var oldName = option.Name;
        option.Name = name;
        option.NormalizedName = name.ToUpperInvariant();
        option.Code = string.IsNullOrWhiteSpace(request.Code) ? null : request.Code.Trim().ToUpperInvariant();
        option.DisplayOrder = request.DisplayOrder;
        option.IsActive = request.IsActive;
        Audit(actorUserId, "metadata.update", oldName == name ? $"{option.Category}: {name}" : $"{option.Category}: {oldName} renamed to {name}");
        await db.SaveChangesAsync(ct);
        cache.Remove(BundleKey);

        var children = await db.MetadataOptions.CountAsync(o => o.ParentId == id, ct);
        var usage = await UsageAsync(option.Category, [id], ct);
        return ToAdmin(option, children, usage.GetValueOrDefault(id));
    }

    public async Task DeleteAsync(Guid actorUserId, Guid id, CancellationToken ct)
    {
        var option = await db.MetadataOptions.FindAsync([id], ct) ?? throw new AppException("not_found", "Value not found.", 404);
        if (MetadataHierarchy.IsLocked(option.Category))
            throw new AppException("locked_list", "This list is fixed and cannot be changed.");

        var children = await db.MetadataOptions.CountAsync(o => o.ParentId == id, ct);
        if (children > 0)
            throw new AppException("has_children", $"{option.Name} still has {children} value(s) under it. Remove or move those first.", 409);
        var usage = (await UsageAsync(option.Category, [id], ct)).GetValueOrDefault(id);
        if (usage > 0)
            throw new AppException("in_use", $"{option.Name} is used by {usage} profile(s). Change those profiles first, or hide the value instead.", 409);

        db.MetadataOptions.Remove(option);
        Audit(actorUserId, "metadata.delete", $"{option.Category}: {option.Name}");
        await db.SaveChangesAsync(ct);
        cache.Remove(BundleKey);
    }

    // ---------- helpers ----------

    /// <summary>How many profiles point at each value. Grows as later slices add caste, star, places and so on to profiles.</summary>
    private async Task<Dictionary<Guid, int>> UsageAsync(MetadataCategory category, IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return [];
        var p = db.MemberProfiles.AsNoTracking();
        IQueryable<Guid?> refs = category switch
        {
            MetadataCategory.MotherTongue => p.Select(x => x.MotherTongueId),
            MetadataCategory.Caste => p.Select(x => x.CasteId),
            MetadataCategory.SubCaste => p.Select(x => x.SubCasteId),
            MetadataCategory.Star => p.Select(x => x.StarId),
            MetadataCategory.Rasi => p.Select(x => x.RasiId),
            MetadataCategory.Education => p.Select(x => x.EducationId),
            MetadataCategory.OccupationType => p.Select(x => x.OccupationTypeId),
            MetadataCategory.Occupation => p.Select(x => x.OccupationId),
            MetadataCategory.Diet => p.Select(x => x.DietId),
            MetadataCategory.Country => p.Select(x => x.WorkCountryId),
            // States, cities and towns can be used as a native place or a work place.
            MetadataCategory.State => p.Select(x => x.NativeStateId).Concat(p.Select(x => x.WorkStateId)),
            MetadataCategory.City => p.Select(x => x.NativeCityId).Concat(p.Select(x => x.WorkCityId)),
            MetadataCategory.Town => p.Select(x => x.NativeTownId).Concat(p.Select(x => x.WorkTownId)),
            _ => Enumerable.Empty<Guid?>().AsQueryable(),
        };
        if (refs is EnumerableQuery) return [];
        return await refs.Where(id => id != null && ids.Contains(id.Value))
            .GroupBy(id => id!.Value).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
    }

    private async Task EnsureUniqueAsync(MetadataCategory category, Guid? parentId, string name, Guid? exceptId, CancellationToken ct)
    {
        var normalized = name.ToUpperInvariant();
        var exists = await db.MetadataOptions.AnyAsync(o => o.Category == category && o.ParentId == parentId
                                                           && o.NormalizedName == normalized && o.Id != exceptId, ct);
        if (exists) throw new AppException("duplicate", $"{name} already exists in this list.", 409);
    }

    private static string Clean(string name) => string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private void Audit(Guid actor, string action, string details)
        => db.AuditLogs.Add(new AuditLog { Id = Guid.CreateVersion7(), ActorUserId = actor, Action = action, Details = details, CreatedAt = time.GetUtcNow() });

    private static AdminMetadataItem ToAdmin(MetadataOption o, int children, int usage)
        => new(o.Id, o.Category, o.Name, o.Code, o.ParentId, o.DisplayOrder, o.IsActive, children, usage);

    private async Task<MetadataBundle> BuildBundleAsync(CancellationToken ct)
    {
        var flat = new[]
        {
            MetadataCategory.Religion, MetadataCategory.Caste, MetadataCategory.SubCaste, MetadataCategory.MotherTongue,
            MetadataCategory.Education, MetadataCategory.OccupationType, MetadataCategory.Occupation, MetadataCategory.Diet,
            MetadataCategory.Star, MetadataCategory.Rasi, MetadataCategory.Country,
        };
        var all = await db.MetadataOptions.AsNoTracking()
            .Where(o => o.IsActive && flat.Contains(o.Category))
            .OrderBy(o => o.DisplayOrder).ThenBy(o => o.Name)
            .ToListAsync(ct);

        IReadOnlyList<MetadataItem> Of(MetadataCategory c) => all.Where(o => o.Category == c).Select(o => new MetadataItem(o.Id, o.Name, o.Code)).ToList();

        var subs = all.Where(o => o.Category == MetadataCategory.SubCaste).ToLookup(o => o.ParentId);
        var castes = all.Where(o => o.Category == MetadataCategory.Caste)
            .Select(c => new CasteItem(c.Id, c.Name, subs[c.Id].Select(s => new MetadataItem(s.Id, s.Name, s.Code)).ToList()))
            .ToList();

        return new MetadataBundle(
            Of(MetadataCategory.Religion), castes, Of(MetadataCategory.MotherTongue), Of(MetadataCategory.Education),
            Of(MetadataCategory.OccupationType), Of(MetadataCategory.Occupation), Of(MetadataCategory.Diet),
            Of(MetadataCategory.Star), Of(MetadataCategory.Rasi), Of(MetadataCategory.Country));
    }
}
