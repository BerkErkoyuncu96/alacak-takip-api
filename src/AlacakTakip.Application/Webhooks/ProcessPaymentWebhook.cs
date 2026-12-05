using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Payments;
using AlacakTakip.Application.Payments.Events;
using AlacakTakip.Domain.Common;
using AlacakTakip.Domain.Payments;
using AlacakTakip.Domain.Webhooks;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Webhooks;

public sealed record ProcessPaymentWebhookCommand(
    string Provider,
    string EventId,
    string EventType,
    DateTimeOffset OccurredAt,
    Guid CustomerId,
    decimal Amount,
    string Currency,
    string RawPayload) : IRequest<WebhookProcessingResult>;

/// <param name="Status">Processed, Duplicate, Ignored veya Failed.</param>
public sealed record WebhookProcessingResult(string Status, Guid? PaymentId, string? Note);

public sealed class ProcessPaymentWebhookValidator : AbstractValidator<ProcessPaymentWebhookCommand>
{
    public ProcessPaymentWebhookValidator()
    {
        RuleFor(x => x.Provider).NotEmpty().MaximumLength(50);
        // Tahsilatın idempotency anahtarı "webhook:{provider}:{eventId}" olacak; toplam 100 karakteri aşmasın.
        RuleFor(x => x.EventId).NotEmpty().MaximumLength(40);
        RuleFor(x => x.EventType).NotEmpty().MaximumLength(50);
        RuleFor(x => x.RawPayload).NotEmpty();

        When(x => x.EventType == ProcessPaymentWebhookHandler.PaymentSucceeded, () =>
        {
            RuleFor(x => x.CustomerId).NotEmpty();
            RuleFor(x => x.Amount).GreaterThan(0);
            RuleFor(x => x.Currency).NotEmpty().Length(3);
        });
    }
}

/// <summary>
/// Ödeme sağlayıcısı bildirimi. İmza doğrulaması API katmanında yapılmıştır; buraya sadece doğrulanmış istek gelir.
/// - Aynı (Provider, EventId) daha önce geldiyse yeniden işlenmez (Duplicate).
/// - payment.succeeded: tahsilat oluşturulur, faturalara mahsup edilir, ledger'a işlenir, outbox'a olay yazılır.
/// - Cari bulunamazsa 500 dönülmez (sağlayıcı sonsuza kadar yeniden dener); olay Failed kaydedilir.
/// - Olay kaydı, tahsilat ve outbox tek SaveChanges = tek transaction.
/// </summary>
public sealed class ProcessPaymentWebhookHandler(IApplicationDbContext db, IReportCache reportCache, TimeProvider time)
    : IRequestHandler<ProcessPaymentWebhookCommand, WebhookProcessingResult>
{
    public const string PaymentSucceeded = "payment.succeeded";

    public async Task<WebhookProcessingResult> Handle(ProcessPaymentWebhookCommand request, CancellationToken cancellationToken)
    {
        var existing = await FindAsync(request.Provider, request.EventId, cancellationToken);
        if (existing is not null)
            return Duplicate(existing);

        var now = time.GetUtcNow();
        var webhookEvent = WebhookEvent.Receive(
            request.Provider, request.EventId, request.EventType, request.OccurredAt, request.RawPayload, now);
        db.WebhookEvents.Add(webhookEvent);

        if (request.EventType != PaymentSucceeded)
        {
            webhookEvent.MarkIgnored($"Desteklenmeyen olay türü: {request.EventType}");
        }
        else if (!await db.Customers.AnyAsync(c => c.Id == request.CustomerId, cancellationToken))
        {
            webhookEvent.MarkFailed($"Cari bulunamadı ({request.CustomerId}). Manuel inceleme gerekli.");
        }
        else
        {
            var payment = Payment.Create(
                request.CustomerId,
                new Money(request.Amount, request.Currency),
                PaymentChannel.Webhook,
                idempotencyKey: $"webhook:{request.Provider}:{request.EventId}",
                receivedAt: request.OccurredAt,
                createdByUserId: null,
                requiresApproval: false);

            db.Payments.Add(payment);
            await PaymentPosting.PostAsync(db, payment, now, cancellationToken);
            db.OutboxMessages.Add(PaymentCompletedIntegrationEvent.ToOutboxMessage(payment, now));
            webhookEvent.MarkProcessed(payment.Id);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            var winner = await FindAsync(request.Provider, request.EventId, cancellationToken);
            if (winner is null)
                throw;

            return Duplicate(winner);
        }

        if (webhookEvent.Status == WebhookEventStatus.Processed)
            await reportCache.InvalidateAsync(request.CustomerId);

        return new WebhookProcessingResult(webhookEvent.Status.ToString(), webhookEvent.PaymentId, webhookEvent.Note);
    }

    private Task<WebhookEvent?> FindAsync(string provider, string eventId, CancellationToken cancellationToken) =>
        db.WebhookEvents
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Provider == provider && e.EventId == eventId, cancellationToken);

    private static WebhookProcessingResult Duplicate(WebhookEvent existing) =>
        new("Duplicate", existing.PaymentId, $"Bu olay daha önce işlendi (ilk sonuç: {existing.Status}).");
}