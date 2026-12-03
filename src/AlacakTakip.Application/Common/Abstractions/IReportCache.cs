namespace AlacakTakip.Application.Common.Abstractions;

/// <summary>
/// Rapor önbelleği bölgesi. Her bölgenin bir sürüm numarası vardır; sürüm artınca bölgedeki
/// eski anahtarların hepsi geçersiz olur (tek tek silmeye gerek kalmaz).
/// </summary>
public sealed record ReportCacheScope(string Region)
{
    /// <summary>Aging raporu tüm carileri kapsar: herhangi bir caride değişiklik onu geçersiz kılar.</summary>
    public static readonly ReportCacheScope Aging = new("aging");

    /// <summary>Ekstre tek bir cariye aittir: sadece o carideki değişiklik onu geçersiz kılar.</summary>
    public static ReportCacheScope Statement(Guid customerId) => new($"statement:{customerId:N}");
}

/// <summary>
/// Rapor önbelleği (cache-aside). Önbellek bir hızlandırıcıdır, bağımlılık değildir:
/// erişilemezse rapor doğrudan veritabanından üretilir, yazma işlemleri asla bu yüzden başarısız olmaz.
/// </summary>
public interface IReportCache
{
    Task<T> GetOrCreateAsync<T>(
        ReportCacheScope scope,
        string variant,
        Func<CancellationToken, Task<T>> factory,
        CancellationToken cancellationToken);

    /// <summary>Bir carinin hareketleri değiştiğinde çağrılır: aging raporu ve o carinin ekstreleri geçersiz olur.</summary>
    Task InvalidateAsync(Guid customerId);
}