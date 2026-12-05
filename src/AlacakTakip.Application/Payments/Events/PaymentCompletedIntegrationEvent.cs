using AlacakTakip.Application.Common.Outbox;
using AlacakTakip.Domain.Payments;

namespace AlacakTakip.Application.Payments.Events;

/// <summary>
/// Tahsilat kesinleşti (ledger'a işlendi). Üç yoldan oluşur: onay gerektirmeyen manuel tahsilat,
/// onaylanan tahsilat, işlenen webhook. Onay bekleyen veya reddedilen tahsilat bu olayı üretmez.
/// </summary>
public sealed record PaymentCompletedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid PaymentId,
    Guid CustomerId,
    decimal Amount,
    string Currency,
    string Channel) : IIntegrationEvent
{
    public const string EventType = "payment.completed";

    public static OutboxMessage ToOutboxMessage(Payment payment, DateTimeOffset completedAt) =>
        OutboxMessage.Create(EventType, new PaymentCompletedIntegrationEvent(
            EventId: Guid.CreateVersion7(),
            OccurredAt: completedAt,
            PaymentId: payment.Id,
            CustomerId: payment.CustomerId,
            Amount: payment.Amount.Amount,
            Currency: payment.Amount.Currency,
            Channel: payment.Channel.ToString()));
}