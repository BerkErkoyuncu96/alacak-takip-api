using System.Text.Json;
using AlacakTakip.Application.Common.Outbox;
using AlacakTakip.Application.Payments.Events;

namespace AlacakTakip.UnitTests.Outbox;

public class OutboxMessageTests
{
    private static PaymentCompletedIntegrationEvent SampleEvent() => new(
        EventId: Guid.CreateVersion7(),
        OccurredAt: new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero),
        PaymentId: Guid.CreateVersion7(),
        CustomerId: Guid.CreateVersion7(),
        Amount: 1500.50m,
        Currency: "TRY",
        Channel: "Manual");

    [Fact]
    public void Create_UsesEventIdAsMessageId_AndSerializesFullEvent()
    {
        var integrationEvent = SampleEvent();

        var message = OutboxMessage.Create(PaymentCompletedIntegrationEvent.EventType, integrationEvent);

        Assert.Equal(integrationEvent.EventId, message.Id);
        Assert.Equal("payment.completed", message.Type);
        Assert.Equal(integrationEvent.OccurredAt, message.OccurredAt);
        Assert.Null(message.ProcessedAt);

        using var json = JsonDocument.Parse(message.Payload);
        Assert.Equal(integrationEvent.PaymentId, json.RootElement.GetProperty("paymentId").GetGuid());
        Assert.Equal(1500.50m, json.RootElement.GetProperty("amount").GetDecimal());
        Assert.Equal("TRY", json.RootElement.GetProperty("currency").GetString());
    }

    [Fact]
    public void MarkFailed_IncrementsAttempts_AndMarkProcessed_ClearsError()
    {
        var message = OutboxMessage.Create(PaymentCompletedIntegrationEvent.EventType, SampleEvent());

        message.MarkFailed("broker kapalı");
        message.MarkFailed("broker kapalı");

        Assert.Equal(2, message.Attempts);
        Assert.Equal("broker kapalı", message.LastError);
        Assert.Null(message.ProcessedAt);

        var processedAt = new DateTimeOffset(2026, 12, 4, 10, 5, 0, TimeSpan.Zero);
        message.MarkProcessed(processedAt);

        Assert.Equal(processedAt, message.ProcessedAt);
        Assert.Null(message.LastError);
    }
}