using Matrimony.Domain.Members;
using Matrimony.Domain.Messaging;
using Matrimony.Domain.Security;
using Matrimony.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Matrimony.Infrastructure.Persistence.Configurations;

internal sealed class MemberProfileConfiguration : IEntityTypeConfiguration<MemberProfile>
{
    public void Configure(EntityTypeBuilder<MemberProfile> b)
    {
        b.ToTable("member_profiles");
        b.HasKey(p => p.UserId);
        b.HasOne<AppUser>().WithOne().HasForeignKey<MemberProfile>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Property(p => p.FirstName).HasMaxLength(60);
        b.Property(p => p.LastName).HasMaxLength(60);
        b.Property(p => p.Gothram).HasMaxLength(60);
        b.Property(p => p.WorkCityText).HasMaxLength(80);
        b.Property(p => p.About).HasMaxLength(1000);
        b.Property(p => p.CreatedFor).HasConversion<string>().HasMaxLength(20);
        b.Property(p => p.Gender).HasConversion<string>().HasMaxLength(10);
        b.Property(p => p.MaritalStatus).HasConversion<string>().HasMaxLength(20);
        b.Property(p => p.PhotoVisibility).HasConversion<string>().HasMaxLength(20);
        b.Ignore(p => p.BasicsCompleted);

        // Every list value is a foreign key to metadata_options. Restrict: a value in use cannot be deleted.
        void Option(System.Linq.Expressions.Expression<Func<MemberProfile, object?>> key)
            => b.HasOne<Matrimony.Domain.Metadata.MetadataOption>().WithMany().HasForeignKey(key).OnDelete(DeleteBehavior.Restrict);
        Option(p => p.MotherTongueId);
        Option(p => p.CasteId);
        Option(p => p.SubCasteId);
        Option(p => p.StarId);
        Option(p => p.RasiId);
        Option(p => p.EducationId);
        Option(p => p.OccupationTypeId);
        Option(p => p.OccupationId);
        Option(p => p.NativeStateId);
        Option(p => p.NativeCityId);
        Option(p => p.NativeTownId);
        Option(p => p.WorkCountryId);
        Option(p => p.WorkStateId);
        Option(p => p.WorkCityId);
        Option(p => p.WorkTownId);
        Option(p => p.DietId);
    }
}

internal sealed class OtpChallengeConfiguration : IEntityTypeConfiguration<OtpChallenge>
{
    public void Configure(EntityTypeBuilder<OtpChallenge> b)
    {
        b.ToTable("otp_challenges");
        b.HasKey(o => o.Id);
        b.Property(o => o.Target).HasMaxLength(254);
        b.Property(o => o.CodeHash).HasMaxLength(128);
        b.Property(o => o.Purpose).HasConversion<string>().HasMaxLength(30);
        b.Property(o => o.Channel).HasConversion<string>().HasMaxLength(10);
        b.HasIndex(o => new { o.UserId, o.Purpose, o.Channel, o.CreatedAt });
        b.HasIndex(o => new { o.Target, o.CreatedAt });
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.ToTable("refresh_tokens");
        b.HasKey(t => t.Id);
        b.Property(t => t.TokenHash).HasMaxLength(64);
        b.HasIndex(t => t.TokenHash).IsUnique();
        b.HasIndex(t => t.UserId);
    }
}

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> b)
    {
        b.ToTable("outbox_messages");
        b.HasKey(m => m.Id);
        b.Property(m => m.To).HasMaxLength(254);
        b.Property(m => m.Subject).HasMaxLength(200);
        b.Property(m => m.Channel).HasConversion<string>().HasMaxLength(10);
        b.Property(m => m.Status).HasConversion<string>().HasMaxLength(10);
        b.HasIndex(m => new { m.Status, m.NextAttemptAt });
    }
}

internal sealed class MetadataOptionConfiguration : IEntityTypeConfiguration<Matrimony.Domain.Metadata.MetadataOption>
{
    public void Configure(EntityTypeBuilder<Matrimony.Domain.Metadata.MetadataOption> b)
    {
        b.ToTable("metadata_options");
        b.HasKey(o => o.Id);
        b.Property(o => o.Category).HasConversion<string>().HasMaxLength(20);
        b.Property(o => o.Name).HasMaxLength(80);
        b.Property(o => o.NormalizedName).HasMaxLength(80);
        b.Property(o => o.Code).HasMaxLength(10);
        b.HasOne<Matrimony.Domain.Metadata.MetadataOption>().WithMany().HasForeignKey(o => o.ParentId).OnDelete(DeleteBehavior.Restrict);
        // One name per list (and per parent). NULLS NOT DISTINCT so top-level lists are unique too.
        b.HasIndex(o => new { o.Category, o.ParentId, o.NormalizedName }).IsUnique().AreNullsDistinct(false);
        b.HasIndex(o => new { o.Category, o.ParentId, o.DisplayOrder });
    }
}

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<Matrimony.Domain.Audit.AuditLog>
{
    public void Configure(EntityTypeBuilder<Matrimony.Domain.Audit.AuditLog> b)
    {
        b.ToTable("audit_logs");
        b.HasKey(a => a.Id);
        b.Property(a => a.Action).HasMaxLength(60);
        b.Property(a => a.Details).HasMaxLength(1000);
        b.HasIndex(a => a.CreatedAt);
    }
}

internal sealed class ProfilePhotoConfiguration : IEntityTypeConfiguration<ProfilePhoto>
{
    public void Configure(EntityTypeBuilder<ProfilePhoto> b)
    {
        b.ToTable("profile_photos");
        b.HasKey(p => p.Id);
        b.HasOne<AppUser>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Property(p => p.LargeKey).HasMaxLength(200);
        b.Property(p => p.ThumbKey).HasMaxLength(200);
        b.HasIndex(p => new { p.UserId, p.SortOrder });
    }
}
