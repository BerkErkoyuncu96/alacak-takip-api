using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Exceptions;
using AlacakTakip.Domain.Common;
using AlacakTakip.Domain.Invoices;
using AlacakTakip.Domain.Ledger;
using AlacakTakip.Domain.Payments;
using AlacakTakip.Domain.Services;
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
/// Manuel tahsilat: kaydı oluşturur, açık faturalara FIFO mahsup eder ve cariye alacak kaydı atar.
/// Hepsi tek SaveChanges = tek transaction: ya hepsi yazılır ya hiçbiri.
/// Faz 3'te eşik üstü tutarlar maker-checker onayına düşecek; Faz 4'te idempotency eşzamanlı isteklere karşı sağlamlaştırılacak.
/// </summary>
public sealed class CreatePaymentHandler(IApplicationDbContext db, TimeProvider time)
    : IRequestHandler<CreatePaymentCommand, CreatePaymentResult>
{
    public async Task<CreatePaymentResult> Handle(CreatePaymentCommand request, CancellationToken cancellationToken)
    {
        var key = request.IdempotencyKey.Trim();

        var existing = await db.Payments
            .AsNoTracking()
            .Include(p => p.Allocations)
            .FirstOrDefaultAsync(p => p.IdempotencyKey == key, cancellationToken);
        if (existing is not null)
            return new CreatePaymentResult(PaymentDto.From(existing), IsDuplicate: true);

        if (!await db.Customers.AnyAsync(c => c.Id == request.CustomerId, cancellationToken))
            throw new NotFoundException("Cari", request.CustomerId);

        var now = time.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var payment = Payment.Create(
            request.CustomerId,
            new Money(request.Amount, request.Currency),
            PaymentChannel.Manual,
            key,
            now,
            requiresApproval: false);

        var openInvoices = await db.Invoices
            .Where(i => i.CustomerId == request.CustomerId && i.Status != InvoiceStatus.Paid)
            .ToListAsync(cancellationToken);

        PaymentAllocator.Allocate(payment, openInvoices, today);

        db.Payments.Add(payment);
        db.LedgerEntries.Add(LedgerEntry.ForPayment(payment, now));
        await db.SaveChangesAsync(cancellationToken);

        return new CreatePaymentResult(PaymentDto.From(payment), IsDuplicate: false);
    }
}
