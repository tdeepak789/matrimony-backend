using Matrimony.Domain.Members;
using Matrimony.Domain.Messaging;
using Matrimony.Domain.Security;
using Matrimony.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Matrimony.Infrastructure.Persistence;

/// <summary>
/// Single EF Core context. Entity sets are added slice by slice. Tables and columns are snake_case
/// (<c>UseSnakeCaseNamingConvention()</c> in DI registration).
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<MemberProfile> MemberProfiles => Set<MemberProfile>();
    public DbSet<OtpChallenge> OtpChallenges => Set<OtpChallenge>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();
    public DbSet<ProfilePhoto> ProfilePhotos => Set<ProfilePhoto>();
    public DbSet<Matrimony.Domain.Metadata.MetadataOption> MetadataOptions => Set<Matrimony.Domain.Metadata.MetadataOption>();
    public DbSet<Matrimony.Domain.Audit.AuditLog> AuditLogs => Set<Matrimony.Domain.Audit.AuditLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        // Friendly snake_case table names for the Identity tables.
        b.Entity<AppUser>().ToTable("users");
        b.Entity<IdentityRole<Guid>>().ToTable("roles");
        b.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");
        b.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        b.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        b.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
        b.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");

        b.Entity<AppUser>().Property(u => u.CreatedAt).HasDefaultValueSql("now()");

        b.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
