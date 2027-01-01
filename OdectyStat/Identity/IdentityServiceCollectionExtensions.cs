using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace OdectyStat1.Identity;

public static class IdentityServiceCollectionExtensions
{
    public static IServiceCollection AddIdentity(this IServiceCollection services, string? connectionString)
    {
        services.AddDbContext<IdentityDbContext>(opt =>
            opt.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable(IdentityDbContext.MigrationsHistoryTable, IdentityDbContext.Schema)));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher<Account>, PasswordHasher<Account>>();
        services.AddScoped<IIdentityService, IdentityService>();
        return services;
    }
}
