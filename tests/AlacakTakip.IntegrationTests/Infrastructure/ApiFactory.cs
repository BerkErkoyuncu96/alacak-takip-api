using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Testcontainers.MsSql;
using Testcontainers.Redis;

namespace AlacakTakip.IntegrationTests.Infrastructure;

/// <summary>
/// Gerçek SQL Server + Redis container'ları üzerinde API'nin tamamını bellekte ayağa kaldırır.
/// Tüm testler tek bir örneği paylaşır (ApiCollection); her test kendi carisini oluşturarak veri izolasyonu sağlar.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string WebhookSecret = "integration-test-webhook-secret-0123456789abcdef";
    public const string WebhookProvider = "demo-pay";
    private const string JwtSigningKey = "integration-test-jwt-signing-key-0123456789abcdefghijklmnopqrstuvwxyz";
    private const string DatabaseName = "AlacakTakip_IntegrationTests";

    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_sql.StartAsync(), _redis.StartAsync());

        var connectionString = new SqlConnectionStringBuilder(_sql.GetConnectionString())
        {
            InitialCatalog = DatabaseName
        }.ConnectionString;

        // Ortam değişkenleri user-secrets'tan SONRA okunur: geliştiricinin yerel ayarlarını ezer,
        // testler her makinede (ve CI'da) yalnızca kendi container'larına bağlanır.
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", connectionString);
        Environment.SetEnvironmentVariable("ConnectionStrings__Redis", _redis.GetConnectionString());
        Environment.SetEnvironmentVariable("ConnectionStrings__RabbitMq", "amqp://unused:unused@localhost:1/");
        Environment.SetEnvironmentVariable("Jwt__SigningKey", JwtSigningKey);
        Environment.SetEnvironmentVariable("Webhooks__PaymentProvider__Secret", WebhookSecret);

        // Şema API açılmadan ÖNCE kurulmalı: açılışta çalışan seeder Users tablosunu bekler.
        await MigrateAsync(connectionString);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development"); // seeder (maker/checker/admin kullanıcıları) çalışsın

        builder.ConfigureTestServices(services =>
        {
            // Bu testler RabbitMQ'yu değil API'yi test eder. Outbox işleyicisi kapalıyken
            // yazılan outbox satırları tabloda kalır ve testler bunları sayabilir.
            var outboxProcessors = services
                .Where(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType?.Name == "OutboxProcessor")
                .ToList();

            foreach (var descriptor in outboxProcessors)
                services.Remove(descriptor);
        });
    }

    /// <summary>Doğrulama için veritabanını doğrudan sorgular (API'nin kendi DbContext'i ile, ayrı bir scope'ta).</summary>
    public async Task<T> QueryDbAsync<T>(Func<IApplicationDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        return await query(db);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _sql.DisposeAsync();
        await _redis.DisposeAsync();
    }

    private static async Task MigrateAsync(string connectionString)
    {
        // AppDbContext'e doğrudan bağımlı olmamak için uygulamanın kendi DI kaydı kullanılır.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(connectionString, "localhost:1", "amqp://unused:unused@localhost:1/");

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = (DbContext)scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        await db.Database.MigrateAsync();
    }
}