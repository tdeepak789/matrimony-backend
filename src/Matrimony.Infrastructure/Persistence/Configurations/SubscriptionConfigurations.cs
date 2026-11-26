using Matrimony.Domain.Subscriptions;
using Matrimony.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Matrimony.Infrastructure.Persistence.Configurations;

internal sealed class PlanConfiguration : IEntityTypeConfiguration<Plan>
{
    public void Configure(EntityTypeBuilder<Plan> b)
    {
        b.ToTable("plans");
        b.HasKey(p => p.Id);
        b.Property(p => p.Code).HasMaxLength(20);
        b.HasIndex(p => p.Code).IsUnique();
        b.Property(p => p.Name).HasMaxLength(40);
        b.Property(p => p.Description).HasMaxLength(300);
        b.Property(p => p.PhotoAccess).HasConversion<string>().HasMaxLength(20);
        b.Property(p => p.ContactAccess).HasConversion<string>().HasMaxLength(20);
        // At most one default plan.
        b.HasIndex(p => p.IsDefault).IsUnique().HasFilter("is_default");
    }
}

internal sealed class MemberSubscriptionConfiguration : IEntityTypeConfiguration<MemberSubscription>
{
    public void Configure(EntityTypeBuilder<MemberSubscription> b)
    {
        b.ToTable("member_subscriptions");
        b.HasKey(s => s.UserId);
        b.HasOne<AppUser>().WithOne().HasForeignKey<MemberSubscription>(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Plan>().WithMany().HasForeignKey(s => s.PlanId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(s => s.ExpiresAt);
    }
}

internal sealed class UpgradeRequestConfiguration : IEntityTypeConfiguration<UpgradeRequest>
{
    public void Configure(EntityTypeBuilder<UpgradeRequest> b)
    {
        b.ToTable("upgrade_requests");
        b.HasKey(r => r.Id);
        b.HasOne<AppUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Plan>().WithMany().HasForeignKey(r => r.PlanId).OnDelete(DeleteBehavior.Restrict);
        b.Property(r => r.Status).HasConversion<string>().HasMaxLength(12);
        b.Property(r => r.Message).HasMaxLength(500);
        b.Property(r => r.AdminNote).HasMaxLength(500);
        b.HasIndex(r => new { r.Status, r.CreatedAt });
        b.HasIndex(r => r.UserId);
    }
}

internal sealed class ShareLinkConfiguration : IEntityTypeConfiguration<ShareLink>
{
    public void Configure(EntityTypeBuilder<ShareLink> b)
    {
        b.ToTable("share_links");
        b.HasKey(l => l.Id);
        b.HasOne<AppUser>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Property(l => l.Token).HasMaxLength(64);
        b.HasIndex(l => l.Token).IsUnique();
        b.HasIndex(l => l.UserId);
    }
}
