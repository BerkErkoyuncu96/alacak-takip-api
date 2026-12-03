using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AlacakTakip.Infrastructure.Persistence;

/// <summary>
/// SADECE geliştirme ortamında: hiç kullanıcı yoksa admin / maker / checker hesaplarını oluşturur.
/// Production'da kullanıcılar yönetim süreciyle açılır; bu parolalar asla canlıya çıkmaz.
/// </summary>
public static class DevelopmentDataSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var time = scope.ServiceProvider.GetRequiredService<TimeProvider>();

        if (await db.Users.AnyAsync(cancellationToken))
            return;

        var now = time.GetUtcNow();
        db.Users.AddRange(
            User.Create("admin", hasher.Hash("Admin123!"), UserRole.Admin, now),
            User.Create("maker", hasher.Hash("Maker123!"), UserRole.Maker, now),
            User.Create("checker", hasher.Hash("Checker123!"), UserRole.Checker, now));

        await db.SaveChangesAsync(cancellationToken);
    }
}