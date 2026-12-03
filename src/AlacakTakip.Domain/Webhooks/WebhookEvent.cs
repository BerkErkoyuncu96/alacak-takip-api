using AlacakTakip.Domain.Common;

namespace AlacakTakip.Domain.Webhooks;

/// <summary>
/// Dış sağlayıcıdan gelen bildirimin kaydı. (Provider, EventId) veritabanında unique:
/// aynı olay ikinci kez işlenemez. Ham gövde (Payload) denetim için olduğu gibi saklanır.
/// </summary>
public sealed class WebhookEvent : Entity
{
    public string Provider { get; private set; } = null!;
    public string EventId { get; private set; } = null!;
    public string EventType { get; private set; } = null!;
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }
    public string Payload { get; private set; } = null!;
    public WebhookEventStatus Status { get; private set; }
    public string? Note { get; private set; }
    public Guid? PaymentId { get; private set; }

    private WebhookEvent() { } // EF Core için

    public static WebhookEvent Receive(
        string provider, string eventId, string eventType, DateTimeOffset occurredAt, string payload, DateTimeOffset receivedAt)
    {
        if (string.IsNullOrWhiteSpace(provider) || string.IsNullOrWhiteSpace(eventId) || string.IsNullOrWhiteSpace(eventType))
            throw new DomainException("Webhook olayında sağlayıcı, olay Id'si ve olay türü zorunlu.");
        if (string.IsNullOrWhiteSpace(payload))
            throw new DomainException("Webhook gövdesi boş olamaz.");

        return new WebhookEvent
        {
            Provider = provider.Trim(),
            EventId = eventId.Trim(),
            EventType = eventType.Trim(),
            OccurredAt = occurredAt,
            ReceivedAt = receivedAt,
            Payload = payload,
            Status = WebhookEventStatus.Received
        };
    }

    public void MarkProcessed(Guid paymentId)
    {
        EnsureUndecided();
        Status = WebhookEventStatus.Processed;
        PaymentId = paymentId;
    }

    public void MarkIgnored(string note)
    {
        EnsureUndecided();
        Status = WebhookEventStatus.Ignored;
        Note = note;
    }

    public void MarkFailed(string note)
    {
        EnsureUndecided();
        Status = WebhookEventStatus.Failed;
        Note = note;
    }

    private void EnsureUndecided()
    {
        if (Status != WebhookEventStatus.Received)
            throw new DomainException($"Webhook olayı zaten karara bağlanmış (durum: {Status}).");
    }
}