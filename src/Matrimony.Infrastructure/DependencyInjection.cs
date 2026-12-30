using Matrimony.Application.Abstractions;
using Matrimony.Application.Auth;
using Matrimony.Application.Metadata;
using Matrimony.Application.Profiles;
using Matrimony.Infrastructure.Identity;
using Matrimony.Infrastructure.Messaging;
using Matrimony.Infrastructure.Metadata;
using Matrimony.Infrastructure.Persistence;
using Matrimony.Infrastructure.Profiles;
using Matrimony.Infrastructure.Security;
using Matrimony.Infrastructure.Storage;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Matrimony.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config, string contentRoot)
    {
        var connection = config.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("ConnectionStrings:Default is not configured.");

        services.AddDbContext<AppDbContext>(o => o
            .UseNpgsql(connection)
            .UseSnakeCaseNamingConvention());

        // Fail fast on weak or missing secrets instead of running with an insecure default.
        services.AddOptions<JwtOptions>().Bind(config.GetSection(JwtOptions.SectionName))
            .Validate(o => o.SigningKey.Length >= 32, "Jwt:SigningKey must be at least 32 characters.").ValidateOnStart();
        services.AddOptions<OtpOptions>().Bind(config.GetSection(OtpOptions.SectionName))
            .Validate(o => o.HmacKey.Length >= 16, "Otp:HmacKey must be at least 16 characters.").ValidateOnStart();
        services.Configure<EmailOptions>(config.GetSection(EmailOptions.SectionName));

        services.AddSingleton(TimeProvider.System);

        services.AddIdentityCore<AppUser>(o =>
            {
                o.User.RequireUniqueEmail = true;
                o.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+";
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                o.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        services.AddScoped<OtpService>();
        services.AddScoped<TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<IMetadataService, MetadataService>();
        services.AddScoped<PhotoService>();
        services.AddScoped<IPhotoService>(sp => sp.GetRequiredService<PhotoService>());
        services.AddScoped<Application.Staff.IPermissionService, Staff.PermissionService>();
        services.AddScoped<Application.Staff.IStaffAccountService, Staff.StaffAccountService>();
        services.AddScoped<Application.Staff.IAuditQueryService, Staff.AuditQueryService>();
        services.AddScoped<Application.Staff.IDirectoryService, Staff.DirectoryService>();
        services.AddScoped<Application.Staff.IReportService, Staff.ReportService>();
        services.AddScoped<Application.Staff.IBiodataService, Staff.BiodataService>();
        services.AddScoped<Application.Support.ISupportService, Support.SupportService>();
        services.AddScoped<Subscriptions.PlanResolver>();
        services.AddScoped<Application.Subscriptions.IPlanResolver>(sp => sp.GetRequiredService<Subscriptions.PlanResolver>());
        services.AddScoped<Application.Subscriptions.ISubscriptionService, Subscriptions.SubscriptionService>();
        services.AddHostedService<Subscriptions.SubscriptionExpiryWorker>();
        services.AddScoped<Discovery.MemberDirectory>();
        services.AddScoped<Application.Discovery.IDiscoveryService, Discovery.DiscoveryService>();
        services.AddScoped<Application.Discovery.IInterestService, Discovery.InterestService>();
        services.AddScoped<Application.Discovery.ISocialService, Discovery.SocialService>();
        services.AddOptions<PhotoOptions>().Bind(config.GetSection(PhotoOptions.SectionName))
            .Validate(o => o.UrlSigningKey.Length >= 32, "Photos:UrlSigningKey must be at least 32 characters.").ValidateOnStart();
        services.AddMemoryCache();

        services.AddScoped<IEmailSender, SmtpEmailSender>();
        services.AddScoped<ISmsSender, ConsoleSmsSender>(); // swapped for a DLT-registered gateway before launch
        services.AddHostedService<OutboxWorker>();

        services.Configure<StorageOptions>(config.GetSection(StorageOptions.SectionName));
        var provider = config.GetSection(StorageOptions.SectionName).Get<StorageOptions>()?.Provider ?? StorageProvider.Local;
        if (provider == StorageProvider.AzureBlob)
            services.AddSingleton<IFileStorage, AzureBlobFileStorage>();
        else
            services.AddSingleton<IFileStorage>(sp => new LocalFileStorage(sp.GetRequiredService<IOptions<StorageOptions>>(), contentRoot));

        return services;
    }

    /// <summary>
    /// Creates the roles, the starter dropdown lists and (once) the first Site Admin.
    /// Safe to run on every start: each step only acts when its data is missing.
    /// </summary>
    public static async Task SeedAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;

        var roles = sp.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var name in Roles.All)
            if (!await roles.RoleExistsAsync(name))
                await roles.CreateAsync(new IdentityRole<Guid>(name) { Id = Guid.CreateVersion7() });

        await MetadataSeeder.SeedAsync(sp.GetRequiredService<AppDbContext>(), sp.GetRequiredService<TimeProvider>());
        await Staff.PermissionService.SeedAsync(sp.GetRequiredService<AppDbContext>(), sp.GetRequiredService<TimeProvider>());
        await Subscriptions.PlanSeeder.SeedAsync(sp.GetRequiredService<AppDbContext>(), sp.GetRequiredService<TimeProvider>());
        await BootstrapAdminAsync(sp);
        await Seed.DemoMemberSeeder.SeedAsync(sp); // development only: needs DemoData settings
    }

    /// <summary>
    /// Creates the first Site Admin from <c>Bootstrap:*</c> settings when no admin exists yet.
    /// Admins are never created through sign-up. After the first admin exists these settings are ignored
    /// and should be removed from the environment.
    /// </summary>
    private static async Task BootstrapAdminAsync(IServiceProvider sp)
    {
        var o = sp.GetRequiredService<IConfiguration>().GetSection(BootstrapOptions.SectionName).Get<BootstrapOptions>();
        if (o is null || string.IsNullOrWhiteSpace(o.AdminEmail) || string.IsNullOrWhiteSpace(o.AdminPassword)) return;

        var users = sp.GetRequiredService<UserManager<AppUser>>();
        if ((await users.GetUsersInRoleAsync(Roles.Admin)).Count > 0) return;

        var phone = PhoneNumbers.Normalize(o.AdminPhone)
            ?? throw new InvalidOperationException("Bootstrap:AdminPhone must be a valid phone number.");
        var adminEmail = o.AdminEmail.Trim().ToLowerInvariant();
        var admin = new AppUser
        {
            Id = Guid.CreateVersion7(),
            UserName = adminEmail,
            PhoneNumber = phone,
            PhoneNumberConfirmed = true,
            Email = adminEmail,
            EmailConfirmed = true,
            CreatedAt = sp.GetRequiredService<TimeProvider>().GetUtcNow(),
        };
        var created = await users.CreateAsync(admin, o.AdminPassword);
        if (!created.Succeeded)
            throw new InvalidOperationException("Could not create the bootstrap admin: " + string.Join("; ", created.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(admin, Roles.Admin);
    }
}
