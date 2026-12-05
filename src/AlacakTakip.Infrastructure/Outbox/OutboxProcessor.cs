using AlacakTakip.Infrastructure.Messaging;
using AlacakTakip.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AlacakTakip.Infrastructure.Outbox;

/// <summary>
/// Outbox'taki yayınlanmamış mesajları periyodik olarak RabbitMQ'ya gönderir.
///
/// - UPDLOCK + READPAST: API'nin birden fazla kopyası çalışsa bile her mesajı tek bir kopya alır;
///   kilitli satırlar beklenmeden atlanır (bir kopya 1-20'yi işlerken diğeri 21-40'ı alır).
/// - At-least-once: Yayın başarılı olup ProcessedAt yazılamadan süreç çökerse mesaj tekrar gönderilir.
///   Tüketici bunu inbox ile ayıklar.
/// - Bir mesaj yayınlanamazsa batch durur (broker büyük ihtimalle kapalı; 20 mesajı tek tek denemenin anlamı yok).
/// </summary>
internal sealed class OutboxProcessor(
    IServiceScopeFactory scopeFactory,
    IMessagePublisher publisher,
    TimeProvider time,
    ILogger<OutboxProcessor> logger) : BackgroundService
{
    private const int BatchSize = 20;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await ProcessBatchAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Veritabanına ulaşılamazsa vs. servis ölmesin; bir sonraki turda tekrar denensin.
                    logger.LogError(ex, "Outbox işlenirken beklenmeyen hata");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Uygulama kapanıyor.
        }
    }

    private async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var messages = await db.OutboxMessages
            .FromSql($"""
                SELECT TOP ({BatchSize}) *
                FROM [OutboxMessages] WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE [ProcessedAt] IS NULL
                ORDER BY [OccurredAt]
                """)
            .ToListAsync(cancellationToken);

        if (messages.Count == 0)
            return;

        var published = 0;
        foreach (var message in messages)
        {
            try
            {
                await publisher.PublishAsync(message.Id, message.Type, message.Payload, cancellationToken);
                message.MarkProcessed(time.GetUtcNow());
                published++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                message.MarkFailed(ex.Message);
                logger.LogWarning(ex,
                    "Outbox mesajı yayınlanamadı, tekrar denenecek (MessageId: {MessageId}, Deneme: {Attempts})",
                    message.Id, message.Attempts);
                break;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        if (published > 0)
            logger.LogInformation("Outbox: {Published}/{Total} mesaj yayınlandı", published, messages.Count);
    }
}