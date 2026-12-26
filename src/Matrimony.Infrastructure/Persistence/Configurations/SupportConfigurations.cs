using Matrimony.Domain.Staff;
using Matrimony.Domain.Support;
using Matrimony.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Matrimony.Infrastructure.Persistence.Configurations;

internal sealed class ManagerPermissionConfiguration : IEntityTypeConfiguration<ManagerPermission>
{
    public void Configure(EntityTypeBuilder<ManagerPermission> b)
    {
        b.ToTable("manager_permissions");
        b.HasKey(p => p.Permission);
        b.Property(p => p.Permission).HasMaxLength(40);
    }
}

internal sealed class SupportTicketConfiguration : IEntityTypeConfiguration<SupportTicket>
{
    public void Configure(EntityTypeBuilder<SupportTicket> b)
    {
        b.ToTable("support_tickets");
        b.HasKey(t => t.Id);
        b.HasOne<AppUser>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Property(t => t.Category).HasConversion<string>().HasMaxLength(20);
        b.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(t => t.Subject).HasMaxLength(150);
        b.Property(t => t.RequestedPhone).HasMaxLength(20);
        b.HasIndex(t => new { t.Status, t.UpdatedAt });
        b.HasIndex(t => t.UserId);
    }
}

internal sealed class TicketMessageConfiguration : IEntityTypeConfiguration<TicketMessage>
{
    public void Configure(EntityTypeBuilder<TicketMessage> b)
    {
        b.ToTable("ticket_messages");
        b.HasKey(m => m.Id);
        b.HasOne<SupportTicket>().WithMany().HasForeignKey(m => m.TicketId).OnDelete(DeleteBehavior.Cascade);
        b.Property(m => m.Body).HasMaxLength(2000);
        b.HasIndex(m => new { m.TicketId, m.CreatedAt });
    }
}
