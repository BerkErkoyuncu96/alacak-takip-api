using System.Text.Json;

namespace AlacakTakip.Application.Common.Outbox;

/// <summary>
/// Transactional outbox kaydı. İş verisiyle AYNI transaction'da yazılır, sonra arka plan işleyicisi tarafından
/// mesaj kuyruğuna yayınlanır. Böylece "veritabanına yazıldı ama mesaj gitmedi" (dual-write) durumu oluşmaz.
/// </summary>
public sealed class OutboxMessage
{
    private const int MaxErrorLength = 2000;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private OutboxMessage() { } // EF Core için

    /// <summary>Mesaj kimliği = olay kimliği. Tüketici tekrarları bununla ayıklar.</summary>
    public Guid Id { get; private set; }

    /// <summary>Olay türü; RabbitMQ'da routing key olarak kullanılır (ör. payment.completed).</summary>
    public string Type { get; private set; } = null!;

    public string Payload { get; private set; } = null!;
    public DateTimeOffset OccurredAt { get; private set; }

    /// <summary>Boşsa henüz yayınlanmadı.</summary>
    public DateTimeOffset? ProcessedAt { get; private set; }

    public int Attempts { get; private set; }
    public string? LastError { get; private set; }

    public static OutboxMessage Create(string type, IIntegrationEvent integrationEvent) => new()
    {
        Id = integrationEvent.EventId,
        Type = type,
        // GetType(): arayüz değil gerçek tip serileştirilsin, olayın tüm alanları JSON'a girsin.
        Payload = JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType(), JsonOptions),
        OccurredAt = integrationEvent.OccurredAt
    };

    public void MarkProcessed(DateTimeOffset processedAt)
    {
        ProcessedAt = processedAt;
        LastError = null;
    }

    public void MarkFailed(string error)
    {
        Attempts++;
        LastError = error.Length <= MaxErrorLength ? error : error[..MaxErrorLength];
    }
}