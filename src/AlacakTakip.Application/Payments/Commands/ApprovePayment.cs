using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Exceptions;
using AlacakTakip.Application.Payments.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Payments.Commands;

public sealed record ApprovePaymentCommand(Guid PaymentId) : IRequest<PaymentDto>;

/// <summary>
/// Onay: tahsilat kesinleşir, faturalara mahsup edilir, cariye işlenir ve outbox'a olay yazılır; hepsi tek transaction.
/// Aynı anda iki onay gelirse RowVersion sayesinde ikincisi DbUpdateConcurrencyException (409) alır
/// ve onun outbox kaydı da yazılmaz.
/// </summary>
public sealed class ApprovePaymentHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IReportCache reportCache,
    TimeProvider time) : IRequestHandler<ApprovePaymentCommand, PaymentDto>
{
    public async Task<PaymentDto> Handle(ApprovePaymentCommand request, CancellationToken cancellationToken)
    {
        var payment = await db.Payments
            .Include(p => p.Allocations)
            .FirstOrDefaultAsync(p => p.Id == request.PaymentId, cancellationToken)
            ?? throw new NotFoundException("Tahsilat", request.PaymentId);

        var now = time.GetUtcNow();
        payment.Approve(currentUser.UserId, now);
        await PaymentPosting.PostAsync(db, payment, now, cancellationToken);
        db.OutboxMessages.Add(PaymentCompletedIntegrationEvent.ToOutboxMessage(payment, now));

        await db.SaveChangesAsync(cancellationToken);
        await reportCache.InvalidateAsync(payment.CustomerId);

        return PaymentDto.From(payment);
    }
}