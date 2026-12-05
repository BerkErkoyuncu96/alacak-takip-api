using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace AlacakTakip.NotificationWorker;

/// <summary>
/// "payment.completed" mesajlarını dinler ve müşteriye bildirim oluşturur (e-posta gönderimi simüle edilir).
///
/// - Manuel ACK: Mesaj ancak bildirim veritabanına yazıldıktan SONRA onaylanır. Arada çökerse mesaj yeniden gelir;
///   inbox tekrar işlemeyi engeller.
/// - İşlenemeyen mesaj (bozuk JSON, eksik MessageId, veritabanı hatası) dead-letter kuyruğuna gider;
///   ana kuyruğu kilitlemez. Yönetim panelinden incelenip geri taşınabilir.
/// - prefetch 10: Broker bu tüketiciye aynı anda en fazla 10 onaylanmamış mesaj verir.
/// - Bağlantı koparsa kütüphane otomatik yeniden bağlanır ve kuyruğu/tüketiciyi yeniden kurar.
/// </summary>
internal sealed class PaymentNotificationConsumer(
    WorkerSettings settings,
    NotificationStore store,
    TimeProvider time,
    ILogger<PaymentNotificationConsumer> logger) : BackgroundService
{
    private const string Exchange = "alacaktakip.events";
    private const string RoutingKey = "payment.completed";
    private const string Queue = "notification.payment-completed";
    private const string DeadLetterExchange = "alacaktakip.events.dlx";
    private const string DeadLetterQueue = "notification.payment-completed.dead";

    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // İlk bağlantı kurulana kadar dene: RabbitMQ veya SQL Server henüz ayağa kalkmamış olabilir.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await store.EnsureSchemaAsync(stoppingToken);
                await ConsumeAsync(stoppingToken); // uygulama kapanana kadar döner
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Bildirim servisi başlatılamadı; {RetryDelay} sonra yeniden denenecek", RetryDelay);

                try { await Task.Delay(RetryDelay, stoppingToken); }
                catch (OperationCanceledException) { return; }
            }
        }
    }

    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            Uri = new Uri(settings.RabbitMqUri),
            ClientProvidedName = "alacaktakip-notification-worker",
            AutomaticRecoveryEnabled = true,
            TopologyRecoveryEnabled = true
        };

        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await DeclareTopologyAsync(channel, stoppingToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 10, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, ea) => HandleAsync(channel, ea, stoppingToken);

        await channel.BasicConsumeAsync(Queue, autoAck: false, consumer: consumer, cancellationToken: stoppingToken);
        logger.LogInformation("Bildirim servisi dinliyor: {Queue}", Queue);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private static async Task DeclareTopologyAsync(IChannel channel, CancellationToken cancellationToken)
    {
        // Yayıncı ile aynı tanım (idempotent: zaten varsa bir şey olmaz)
        await channel.ExchangeDeclareAsync(
            exchange: Exchange, type: ExchangeType.Topic, durable: true, autoDelete: false,
            cancellationToken: cancellationToken);

        // Dead-letter: reddedilen mesajların düştüğü yer
        await channel.ExchangeDeclareAsync(
            exchange: DeadLetterExchange, type: ExchangeType.Fanout, durable: true, autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            queue: DeadLetterQueue, durable: true, exclusive: false, autoDelete: false,
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            queue: DeadLetterQueue, exchange: DeadLetterExchange, routingKey: string.Empty,
            cancellationToken: cancellationToken);

        // Ana kuyruk: reddedilen mesaj otomatik olarak dead-letter exchange'e gider
        await channel.QueueDeclareAsync(
            queue: Queue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?> { ["x-dead-letter-exchange"] = DeadLetterExchange },
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            queue: Queue, exchange: Exchange, routingKey: RoutingKey,
            cancellationToken: cancellationToken);
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs ea, CancellationToken cancellationToken)
    {
        var rawMessageId = ea.BasicProperties.MessageId;

        try
        {
            if (!Guid.TryParse(rawMessageId, out var messageId))
                throw new InvalidOperationException("MessageId eksik veya geçersiz.");

            var message = JsonSerializer.Deserialize<PaymentCompletedMessage>(ea.Body.Span, JsonOptions)
                ?? throw new InvalidOperationException("Mesaj gövdesi boş.");

            var notification = Notification.ForPaymentCompleted(message, time.GetUtcNow());
            var isNew = await store.TryStoreAsync(messageId, ea.RoutingKey, notification, cancellationToken);

            if (isNew)
            {
                logger.LogInformation(
                    "[SİMÜLASYON] E-posta gönderildi: Cari {CustomerId}, {Amount} {Currency}, Tahsilat {PaymentId} (MessageId: {MessageId})",
                    message.CustomerId, message.Amount, message.Currency, message.PaymentId, messageId);
            }
            else
            {
                logger.LogInformation(
                    "Mesaj daha önce işlenmiş, atlandı (MessageId: {MessageId}, Redelivered: {Redelivered})",
                    messageId, ea.Redelivered);
            }

            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Mesaj işlenemedi, dead-letter kuyruğuna gönderiliyor (MessageId: {MessageId})", rawMessageId);
            await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, cancellationToken: cancellationToken);
        }
    }
}