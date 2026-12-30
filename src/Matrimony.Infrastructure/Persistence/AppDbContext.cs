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
    public DbSet<Matrimony.Domain.Matching.PartnerPreference> PartnerPreferences => Set<Matrimony.Domain.Matching.PartnerPreference>();
    public DbSet<Matrimony.Domain.Social.Interest> Interests => Set<Matrimony.Domain.Social.Interest>();
    public DbSet<Matrimony.Domain.Social.ShortlistEntry> Shortlists => Set<Matrimony.Domain.Social.ShortlistEntry>();
    public DbSet<Matrimony.Domain.Social.Block> Blocks => Set<Matrimony.Domain.Social.Block>();
    public DbSet<Matrimony.Domain.Social.ProfileReport> ProfileReports => Set<Matrimony.Domain.Social.ProfileReport>();
    public DbSet<Matrimony.Domain.Subscriptions.Plan> Plans => Set<Matrimony.Domain.Subscriptions.Plan>();
    public DbSet<Matrimony.Domain.Subscriptions.MemberSubscription> MemberSubscriptions => Set<Matrimony.Domain.Subscriptions.MemberSubscription>();
    public DbSet<Matrimony.Domain.Subscriptions.UpgradeRequest> UpgradeRequests => Set<Matrimony.Domain.Subscriptions.UpgradeRequest>();
    public DbSet<Matrimony.Domain.Subscriptions.ShareLink> ShareLinks => Set<Matrimony.Domain.Subscriptions.ShareLink>();
    public DbSet<Matrimony.Domain.Staff.ManagerPermission> ManagerPermissions => Set<Matrimony.Domain.Staff.ManagerPermission>();
    public DbSet<Matrimony.Domain.Support.SupportTicket> SupportTickets => Set<Matrimony.Domain.Support.SupportTicket>();
    public DbSet<Matrimony.Domain.Support.TicketMessage> TicketMessages => Set<Matrimony.Domain.Support.TicketMessage>();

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
        // A mobile number belongs to whoever verified it; unverified numbers are plain details and may repeat.
        b.Entity<AppUser>().HasIndex(u => u.PhoneNumber).IsUnique().HasFilter("phone_number_confirmed").HasDatabaseName("ux_users_verified_phone");

        b.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
