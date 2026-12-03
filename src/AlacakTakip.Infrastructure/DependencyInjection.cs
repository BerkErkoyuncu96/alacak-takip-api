using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Infrastructure.Authentication;
using AlacakTakip.Infrastructure.Persistence;
using AlacakTakip.Infrastructure.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AlacakTakip.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        // Yazma tarafı: EF Core
        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        // Okuma tarafı (raporlar): Dapper + stored procedure
        services.AddSingleton(new SqlConnectionFactory(connectionString));
        services.AddScoped<IReportQueries, DapperReportQueries>();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();

        return services;
    }
}