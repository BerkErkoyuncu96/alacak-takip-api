using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Exceptions;
using AlacakTakip.Application.Payments.Events;
using AlacakTakip.Domain.Common;
using AlacakTakip.Domain.Payments;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Payments.Commands;

public sealed record CreatePaymentCommand(Guid CustomerId, decimal Amount, string Currency, string IdempotencyKey)
    : IRequest<CreatePaymentResult>;

/// <param name="IsDuplicate">Aynı Idempotency-Key ile daha önce işlenmişse true; yeni kayıt oluşturulmaz.</param>
public sealed record CreatePaymentResult(PaymentDto Payment, bool IsDuplicate);

public sealed class CreatePaymentValidator : AbstractValidator<CreatePaymentCommand>
{
    public CreatePaymentValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(100)
            .WithMessage("Idempotency-Key header'ı zorunlu ve en fazla 100 karakter olabilir.");
    }
}

/// <summary>
/// Manuel tahsilat. Idempotency iki katmanlı:
/// 1) Önce anahtar aranır; varsa ilk sonucu döner (hızlı yol).
/// 2) Aynı anahtarla eşzamanlı gelen istekler 1. kontrolü birlikte geçebilir. Bu durumda veritabanındaki
///    unique index ikinci kaydı reddeder; yakalanır ve kazanan kayıt döndürülür. Kaynak doğru = veritabanı.
/// Anahtar farklı içerikle tekrar gelirse 422.
/// Kesinleşen tahsilat için outbox'a "payment.completed" olayı yazılır (aynı transaction).
/// </summary>
public sealed class CreatePaymentHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    PaymentApprovalOptions approvalOptions,
    IReportCache reportCache,
    TimeProvider time) : IRequestHandler<CreatePaymentCommand, CreatePaymentResult>
{
    public async Task<CreatePaymentResult> Handle(CreatePaymentCommand request, CancellationToken cancellationToken)
    {
        var key = request.IdempotencyKey.Trim();

        var existing = await FindByKeyAsync(key, cancellationToken);
        if (existing is not null)
            return Replay(existing, request);

        if (!await db.Customers.AnyAsync(c => c.Id == request.CustomerId, cancellationToken))
            throw new NotFoundException("Cari", request.CustomerId);

        var now = time.GetUtcNow();
        var amount = new Money(request.Amount, request.Currency);
        var requiresApproval = approvalOptions.RequiresApproval(amount);

        var payment = Payment.Create(
            request.CustomerId,
            amount,
            PaymentChannel.Manual,
            key,
            now,
            createdByUserId: currentUser.UserId,
            requiresApproval: requiresApproval);

        db.Payments.Add(payment);

        if (!requiresApproval)
        {
            await PaymentPosting.PostAsync(db, payment, now, cancellationToken);
            db.OutboxMessages.Add(PaymentCompletedIntegrationEvent.ToOutboxMessage(payment, now));
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Aynı anahtarla eşzamanlı gelen başka bir istek bizden önce kaydetmiş olabilir.
            // Bu durumda bizim outbox kaydımız da yazılmadı (aynı transaction): mükerrer bildirim oluşmaz.
            var winner = await FindByKeyAsync(key, cancellationToken);
            if (winner is null)
                throw;

            return Replay(winner, request);
        }

        // Onay bekleyen tahsilat ledger'a işlenmedi; raporlar değişmedi, önbelleğe dokunmaya gerek yok.
        if (!requiresApproval)
            await reportCache.InvalidateAsync(payment.CustomerId);

        return new CreatePaymentResult(PaymentDto.From(payment), IsDuplicate: false);
    }

    private Task<Payment?> FindByKeyAsync(string key, CancellationToken cancellationToken) =>
        db.Payments
            .AsNoTracking()
            .Include(p => p.Allocations)
            .FirstOrDefaultAsync(p => p.IdempotencyKey == key, cancellationToken);

    /// <summary>Kayıtlı sonucu döner; ama yalnızca istek aynıysa.</summary>
    private static CreatePaymentResult Replay(Payment existing, CreatePaymentCommand request)
    {
        var isSameRequest = existing.CustomerId == request.CustomerId
                            && existing.Amount == new Money(request.Amount, request.Currency);

        if (!isSameRequest)
            throw new IdempotencyKeyReuseException();

        return new CreatePaymentResult(PaymentDto.From(existing), IsDuplicate: true);
    }
}