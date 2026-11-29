using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AlacakTakip.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));

        // Handler'lar IApplicationDbContext ister; aynı scope'taki AppDbContext örneği verilir.
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        // Saat bağımlılığı: testlerde sahte zaman verebilmek için DateTime.Now yerine TimeProvider.
        services.AddSingleton(TimeProvider.System);

        return services;
    }
}
