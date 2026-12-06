using System.Net;
using System.Text.Json;
using AlacakTakip.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;

namespace AlacakTakip.IntegrationTests.Messaging;

[Collection(ApiCollection.Name)]
public sealed class OutboxPublishingTests(ApiFactory factory)
{
    private const string Exchange = "alacaktakip.events";
    private const string RoutingKey = "payment.completed";

    [Fact]
    public async Task Completed_payment_reaches_RabbitMQ_with_outbox_id_as_message_id_and_is_marked_processed()
    {
        // Test kendi geçici kuyruğunu bağlar: sadece bu andan sonra yayınlanan mesajları görür.
        var connectionFactory = new ConnectionFactory { Uri = new Uri(factory.RabbitMqConnectionString) };
        await using var connection = await connectionFactory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        await channel.ExchangeDeclareAsync(exchange: Exchange, type: ExchangeType.Topic, durable: true, autoDelete: false);
        var queue = (await channel.QueueDeclareAsync(queue: "", durable: false, exclusive: true, autoDelete: true)).QueueName;
        await channel.QueueBindAsync(queue: queue, exchange: Exchange, routingKey: RoutingKey);

        var client = await factory.CreateMakerClientAsync();
        var customerId = await client.CreateCustomerAsync();
        var response = await client.PostPaymentAsync(customerId, 300m);
        await TestApi.EnsureStatusAsync(response, HttpStatusCode.Created);
        var paymentId = await TestApi.ReadIdAsync(response);

        var outboxId = await factory.QueryDbAsync(db => db.OutboxMessages
            .Where(m => m.Payload.Contains(paymentId.ToString()))
            .Select(m => m.Id)
            .SingleAsync());

        // Outbox işleyicisi 2 sn'de bir çalışır; mesajın gelmesini en fazla 20 sn bekle.
        BasicGetResult? received = null;
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (received is null && DateTime.UtcNow < deadline)
        {
            var result = await channel.BasicGetAsync(queue, autoAck: true);
            if (result is null)
                await Task.Delay(250);
            else if (result.BasicProperties.MessageId == outboxId.ToString())
                received = result;
        }

        Assert.NotNull(received);
        Assert.Equal(RoutingKey, received.RoutingKey);
        Assert.Equal(DeliveryModes.Persistent, received.BasicProperties.DeliveryMode);

        using var payload = JsonDocument.Parse(received.Body.ToArray());
        Assert.Equal(paymentId, payload.RootElement.GetProperty("paymentId").GetGuid());
        Assert.Equal(customerId, payload.RootElement.GetProperty("customerId").GetGuid());
        Assert.Equal(300m, payload.RootElement.GetProperty("amount").GetDecimal());

        // Yayın onaylandıktan sonra outbox satırı işaretlenmiş olmalı.
        var processedAt = await WaitForProcessedAtAsync(outboxId, TimeSpan.FromSeconds(5));
        Assert.NotNull(processedAt);
    }

    private async Task<DateTimeOffset?> WaitForProcessedAtAsync(Guid outboxId, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var processedAt = await factory.QueryDbAsync(db => db.OutboxMessages
                .Where(m => m.Id == outboxId)
                .Select(m => m.ProcessedAt)
                .SingleAsync());

            if (processedAt is not null)
                return processedAt;

            await Task.Delay(250);
        }

        return null;
    }
}