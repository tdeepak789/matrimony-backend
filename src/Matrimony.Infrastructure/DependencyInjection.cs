using Matrimony.Application.Abstractions;
using Matrimony.Infrastructure.Persistence;
using Matrimony.Infrastructure.Storage;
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

        services.Configure<StorageOptions>(config.GetSection(StorageOptions.SectionName));
        var provider = config.GetSection(StorageOptions.SectionName).Get<StorageOptions>()?.Provider ?? StorageProvider.Local;
        if (provider == StorageProvider.AzureBlob)
            services.AddSingleton<IFileStorage, AzureBlobFileStorage>();
        else
            services.AddSingleton<IFileStorage>(sp => new LocalFileStorage(sp.GetRequiredService<IOptions<StorageOptions>>(), contentRoot));

        return services;
    }
}
