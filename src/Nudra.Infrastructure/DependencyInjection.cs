using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nudra.Application;

namespace Nudra.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var connection = config.GetConnectionString("Default")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:Default is not configured (set it as an environment variable).");
        // SQL Server is the production provider (MonsterASP). SQLite exists only
        // so the app can be demoed/tested locally without a SQL Server install:
        // set Database__Provider=Sqlite and ConnectionStrings__Default=Data Source=nudra-demo.db
        var provider = config["Database:Provider"] ?? "SqlServer";
        if (string.Equals(provider, "Sqlite", StringComparison.OrdinalIgnoreCase))
            services.AddDbContext<AppDbContext>(o => o.UseSqlite(connection));
        else
            services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connection,
                sql => sql.EnableRetryOnFailure(3, TimeSpan.FromSeconds(5), null)));
        services.AddScoped<EfRepository>();
        services.AddScoped<IProductRepository>(sp => sp.GetRequiredService<EfRepository>());
        services.AddScoped<IUserRepository>(sp => sp.GetRequiredService<EfRepository>());
        services.AddScoped<ILogRepository>(sp => sp.GetRequiredService<EfRepository>());
        services.AddScoped<IQuoteRepository>(sp => sp.GetRequiredService<EfRepository>());
        services.AddScoped<IConfiguratorRepository>(sp => sp.GetRequiredService<EfRepository>());
        services.AddScoped<ISyncRepository>(sp => sp.GetRequiredService<EfRepository>());
        services.AddScoped<ISettingsRepository>(sp => sp.GetRequiredService<EfRepository>());
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IExcelService, ExcelService>();
        services.AddHttpClient<IStoreSyncSource, StoreSyncClient>(client =>
        {
            client.BaseAddress = new Uri(config["StoreSync:BaseUrl"]
                ?? "https://example.com/api/ecommerce/");
            client.Timeout = TimeSpan.FromSeconds(60);
        });
        return services;
    }
}
