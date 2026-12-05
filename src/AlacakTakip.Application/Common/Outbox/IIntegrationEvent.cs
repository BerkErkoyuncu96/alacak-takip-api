namespace AlacakTakip.Application.Common.Outbox;

/// <summary>
/// Sistem dışına (başka servislere) yayınlanan olay. EventId, tüketicide tekrar kontrolü (inbox) için mesaj kimliği olur.
/// </summary>
public interface IIntegrationEvent
{
    Guid EventId { get; }
    DateTimeOffset OccurredAt { get; }
}