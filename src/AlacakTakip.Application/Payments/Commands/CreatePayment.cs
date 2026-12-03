using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Exceptions;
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
/// Manuel tahsilat. Eşik altıysa hemen kesinleşir (mahsup + ledger, tek transaction).
/// Eşik ve üstüyse PendingApproval olarak kaydedilir; mahsup ve ledger onay anında yapılır.
/// </summary>
public sealed class CreatePaymentHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    PaymentApprovalOptions approvalOptions,
    TimeProvider time) : IRequestHandler<CreatePaymentCommand, CreatePaymentResult>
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
            await PaymentPosting.PostAsync(db, payment, now, cancellationToken);

        await db.SaveChangesAsync(cancellationToken);

        return new CreatePaymentResult(PaymentDto.From(payment), IsDuplicate: false);
    }
}