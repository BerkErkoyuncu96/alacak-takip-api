using System.Text.Json;
using AlacakTakip.Application.Common.Abstractions;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace AlacakTakip.Infrastructure.Caching;

/// <summary>
/// Redis ile cache-aside + sürüm anahtarlı invalidation.
///
/// Anahtar biçimi:   alacaktakip:{bölge}:v{sürüm}:{varyant}     ör. alacaktakip:aging:v7:2026-12-04:all:TRY
/// Sürüm anahtarı:   alacaktakip:{bölge}:version                ör. alacaktakip:aging:version = 7
///
/// Invalidation = sürümü 1 artırmak (INCR, atomik). Eski sürümlü anahtarlar artık hiç okunmaz ve TTL ile kendiliğinden silinir.
/// Böylece silinecek anahtarları KEYS/SCAN ile aramaya gerek kalmaz (KEYS canlı ortamda Redis'i kilitler).
///
/// Redis'e ulaşılamazsa: okumada veritabanına gidilir, invalidation'da uyarı loglanır; asla exception fırlatılmaz.
/// Bağlantı yokken komut hiç gönderilmez (fail-fast): aksi halde kütüphane her komutu 5 sn kuyrukta bekletir
/// ve Redis çöktüğünde sistem cache'siz halinden bile yavaş çalışır.
/// </summary>
internal sealed class RedisReportCache(IConnectionMultiplexer redis, ILogger<RedisReportCache> logger) : IReportCache
{
    private const string Prefix = "alacaktakip:";
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<T> GetOrCreateAsync<T>(
        ReportCacheScope scope,
        string variant,
        Func<CancellationToken, Task<T>> factory,
        CancellationToken cancellationToken)
    {
        if (!redis.IsConnected)
        {
            logger.LogWarning("Redis bağlantısı yok; rapor doğrudan veritabanından üretiliyor ({CacheRegion})", scope.Region);
            return await factory(cancellationToken);
        }

        string? key = null;

        try
        {
            var database = redis.GetDatabase();
            var version = (long?)await database.StringGetAsync(VersionKey(scope.Region)) ?? 0;
            key = $"{Prefix}{scope.Region}:v{version}:{variant}";

            var cached = await database.StringGetAsync(key);
            if (cached.HasValue)
            {
                logger.LogInformation("Cache HIT {CacheKey}", key);
                return JsonSerializer.Deserialize<T>(cached.ToString(), JsonOptions)!;
            }

            logger.LogInformation("Cache MISS {CacheKey}", key);
        }
        catch (Exception ex) when (IsRedisFailure(ex))
        {
            // Bağlantı tam bu anda koptuysa buraya düşer (tek seferlik gecikme); sonraki istekler yukarıdaki kontrolle hızlı geçer.
            logger.LogWarning(ex, "Redis'e ulaşılamadı; rapor doğrudan veritabanından üretiliyor ({CacheRegion})", scope.Region);
            key = null;
        }

        var value = await factory(cancellationToken);

        if (key is not null)
        {
            try
            {
                await redis.GetDatabase().StringSetAsync(key, JsonSerializer.Serialize(value, JsonOptions), Ttl);
            }
            catch (Exception ex) when (IsRedisFailure(ex))
            {
                logger.LogWarning(ex, "Rapor önbelleğe yazılamadı ({CacheKey})", key);
            }
        }

        return value;
    }

    public async Task InvalidateAsync(Guid customerId)
    {
        if (!redis.IsConnected)
        {
            logger.LogWarning(
                "Redis bağlantısı yok; rapor önbelleği geçersiz kılınamadı, raporlar en geç {CacheTtl} içinde güncellenecek (Cari: {CustomerId})",
                Ttl, customerId);
            return;
        }

        try
        {
            var database = redis.GetDatabase();
            await Task.WhenAll(
                database.StringIncrementAsync(VersionKey(ReportCacheScope.Aging.Region)),
                database.StringIncrementAsync(VersionKey(ReportCacheScope.Statement(customerId).Region)));

            logger.LogInformation("Rapor önbelleği geçersiz kılındı (Cari: {CustomerId})", customerId);
        }
        catch (Exception ex) when (IsRedisFailure(ex))
        {
            logger.LogWarning(ex,
                "Rapor önbelleği geçersiz kılınamadı; raporlar en geç {CacheTtl} içinde güncellenecek (Cari: {CustomerId})",
                Ttl, customerId);
        }
    }

    private static string VersionKey(string region) => $"{Prefix}{region}:version";

    // RedisTimeoutException, TimeoutException'dan türediği için ikisi birlikte yakalanır.
    private static bool IsRedisFailure(Exception ex) => ex is RedisException or TimeoutException;
}