using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Exceptions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Payments.Commands;

public sealed record RejectPaymentCommand(Guid PaymentId, string Reason) : IRequest<PaymentDto>;

public sealed class RejectPaymentValidator : AbstractValidator<RejectPaymentCommand>
{
    public RejectPaymentValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

/// <summary>Red: tahsilat Rejected olur; mahsup ve ledger kaydı hiç oluşmaz. Gerekçe denetim için saklanır.</summary>
public sealed class RejectPaymentHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider time) : IRequestHandler<RejectPaymentCommand, PaymentDto>
{
    public async Task<PaymentDto> Handle(RejectPaymentCommand request, CancellationToken cancellationToken)
    {
        var payment = await db.Payments
            .Include(p => p.Allocations)
            .FirstOrDefaultAsync(p => p.Id == request.PaymentId, cancellationToken)
            ?? throw new NotFoundException("Tahsilat", request.PaymentId);

        payment.Reject(currentUser.UserId, time.GetUtcNow(), request.Reason);

        await db.SaveChangesAsync(cancellationToken);
        return PaymentDto.From(payment);
    }
}