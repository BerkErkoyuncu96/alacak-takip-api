using System.Text;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace AlacakTakip.Infrastructure.Messaging;

/// <summary>
/// RabbitMQ yayıncısı. Tek bağlantı + tek kanal, uygulama boyunca paylaşılır (kanal thread-safe olmadığı için kilitli).
/// - Publisher confirms: BasicPublishAsync, broker mesajı kabul edene kadar döner; reddedilirse exception fırlar.
/// - mandatory: true: Mesajı alacak kuyruk yoksa sessizce kaybolmaz, hata olarak döner; mesaj outbox'ta bekler.
/// - Persistent: Broker yeniden başlasa bile kalıcı kuyruktaki mesaj kaybolmaz.
/// Bağlantı koparsa bir sonraki yayında yeniden kurulur (otomatik kurtarma kapalı: yeniden denemeyi outbox yönetir).
/// </summary>
internal sealed class RabbitMqPublisher(RabbitMqOptions options, TimeProvider time, ILogger<RabbitMqPublisher> logger)
    : IMessagePublisher, IAsyncDisposable
{
    public const string Exchange = "alacaktakip.events";

    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishAsync(Guid messageId, string type, string payload, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            var channel = await GetChannelAsync(cancellationToken);

            var properties = new BasicProperties
            {
                MessageId = messageId.ToString(),
                Type = type,
                ContentType = "application/json",
                DeliveryMode = DeliveryModes.Persistent,
                Timestamp = new AmqpTimestamp(time.GetUtcNow().ToUnixTimeSeconds())
            };

            await channel.BasicPublishAsync(
                exchange: Exchange,
                routingKey: type,
                mandatory: true,
                basicProperties: properties,
                body: Encoding.UTF8.GetBytes(payload),
                cancellationToken: cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true })
            return _channel;

        await ResetAsync();

        var factory = new ConnectionFactory
        {
            Uri = new Uri(options.Uri),
            ClientProvidedName = "alacaktakip-api-outbox",
            AutomaticRecoveryEnabled = false
        };

        _connection = await factory.CreateConnectionAsync(cancellationToken);
        _channel = await _connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken);

        await _channel.ExchangeDeclareAsync(
            exchange: Exchange, type: ExchangeType.Topic, durable: true, autoDelete: false,
            cancellationToken: cancellationToken);

        logger.LogInformation("RabbitMQ bağlantısı kuruldu (exchange: {Exchange})", Exchange);
        return _channel;
    }

    private async Task ResetAsync()
    {
        try
        {
            if (_channel is not null) await _channel.DisposeAsync();
            if (_connection is not null) await _connection.DisposeAsync();
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Eski RabbitMQ bağlantısı kapatılırken hata (yok sayıldı)");
        }

        _channel = null;
        _connection = null;
    }

    public async ValueTask DisposeAsync()
    {
        await ResetAsync();
        _lock.Dispose();
    }
}