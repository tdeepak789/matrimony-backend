using Microsoft.EntityFrameworkCore;

namespace Matrimony.Infrastructure.Persistence;

/// <summary>
/// Single EF Core context. Entity sets are added slice by slice (accounts, profiles, interests, plans, ...).
/// Tables and columns use snake_case through <c>UseSnakeCaseNamingConvention()</c> in DI registration.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
