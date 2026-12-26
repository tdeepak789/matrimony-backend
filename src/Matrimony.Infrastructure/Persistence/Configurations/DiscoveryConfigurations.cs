using Matrimony.Domain.Matching;
using Matrimony.Domain.Social;
using Matrimony.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Matrimony.Infrastructure.Persistence.Configurations;

internal sealed class PartnerPreferenceConfiguration : IEntityTypeConfiguration<PartnerPreference>
{
    public void Configure(EntityTypeBuilder<PartnerPreference> b)
    {
        b.ToTable("partner_preferences");
        b.HasKey(p => p.UserId);
        b.HasOne<AppUser>().WithOne().HasForeignKey<PartnerPreference>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        // Lists are stored as PostgreSQL arrays (uuid[] / text[]); an empty array means "Any".
        b.PrimitiveCollection(p => p.MaritalStatuses).ElementType().HasConversion<string>().HasMaxLength(20);
    }
}

internal sealed class InterestConfiguration : IEntityTypeConfiguration<Interest>
{
    public void Configure(EntityTypeBuilder<Interest> b)
    {
        b.ToTable("interests");
        b.HasKey(i => i.Id);
        b.HasOne<AppUser>().WithMany().HasForeignKey(i => i.SenderId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<AppUser>().WithMany().HasForeignKey(i => i.ReceiverId).OnDelete(DeleteBehavior.Cascade);
        b.Property(i => i.Status).HasConversion<string>().HasMaxLength(12);
        b.HasIndex(i => new { i.SenderId, i.ReceiverId }).IsUnique();
        b.HasIndex(i => new { i.ReceiverId, i.Status });
        b.HasIndex(i => new { i.SenderId, i.CreatedAt });
    }
}

internal sealed class ShortlistConfiguration : IEntityTypeConfiguration<ShortlistEntry>
{
    public void Configure(EntityTypeBuilder<ShortlistEntry> b)
    {
        b.ToTable("shortlists");
        b.HasKey(s => new { s.UserId, s.TargetUserId });
        b.HasOne<AppUser>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<AppUser>().WithMany().HasForeignKey(s => s.TargetUserId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class BlockConfiguration : IEntityTypeConfiguration<Block>
{
    public void Configure(EntityTypeBuilder<Block> b)
    {
        b.ToTable("blocks");
        b.HasKey(x => new { x.BlockerId, x.BlockedId });
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.BlockerId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<AppUser>().WithMany().HasForeignKey(x => x.BlockedId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.BlockedId);
    }
}

internal sealed class ProfileReportConfiguration : IEntityTypeConfiguration<ProfileReport>
{
    public void Configure(EntityTypeBuilder<ProfileReport> b)
    {
        b.ToTable("profile_reports");
        b.HasKey(r => r.Id);
        b.HasOne<AppUser>().WithMany().HasForeignKey(r => r.ReporterId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<AppUser>().WithMany().HasForeignKey(r => r.ReportedId).OnDelete(DeleteBehavior.Cascade);
        b.Property(r => r.Reason).HasConversion<string>().HasMaxLength(20);
        b.Property(r => r.Status).HasConversion<string>().HasMaxLength(12);
        b.Property(r => r.Details).HasMaxLength(1000);
        b.Property(r => r.StaffNote).HasMaxLength(500);
        b.HasIndex(r => new { r.Status, r.CreatedAt });
        b.HasIndex(r => new { r.ReporterId, r.CreatedAt });
    }
}
