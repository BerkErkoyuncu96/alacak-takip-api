using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Infrastructure.Authentication;
using AlacakTakip.Infrastructure.Caching;
using AlacakTakip.Infrastructure.Messaging;
using AlacakTakip.Infrastructure.Outbox;
using AlacakTakip.Infrastructure.Persistence;
using AlacakTakip.Infrastructure.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace AlacakTakip.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, string connectionString, string redisConnectionString, string rabbitMqUri)
    {
        // Yazma tarafı: EF Core
        // Deadlock (1205), bağlantı kopması gibi geçici hatalarda SaveChanges otomatik yeniden denenir.
        // Not: Bu açıkken elle başlatılan transaction'lar CreateExecutionStrategy().ExecuteAsync içinde olmalı.
        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString, sql =>
            sql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(2), errorNumbersToAdd: null)));
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        // Okuma tarafı (raporlar): Dapper + stored procedure
        services.AddSingleton(new SqlConnectionFactory(connectionString));
        services.AddScoped<IReportQueries, DapperReportQueries>();

        // Önbellek: Redis. Bağlantı tek ve uygulama boyunca paylaşılır (ConnectionMultiplexer thread-safe'tir).
        // AbortOnConnectFail=false: Redis kapalıyken de uygulama açılır; bağlantı arka planda yeniden denenir.
        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var options = ConfigurationOptions.Parse(redisConnectionString);
            options.AbortOnConnectFail = false;
            return ConnectionMultiplexer.Connect(options);
        });
        services.AddSingleton<IReportCache, RedisReportCache>();

        // Mesajlaşma: transactional outbox → RabbitMQ
        services.AddSingleton(new RabbitMqOptions(rabbitMqUri));
        services.AddSingleton<IMessagePublisher, RabbitMqPublisher>();
        services.AddHostedService<OutboxProcessor>();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();

        return services;
    }
}