using AlacakTakip.Domain.Payments;

namespace AlacakTakip.Application.Payments;

public sealed record PaymentAllocationDto(Guid InvoiceId, decimal Amount);

public sealed record PaymentDto(
    Guid Id,
    Guid CustomerId,
    decimal Amount,
    string Currency,
    PaymentChannel Channel,
    PaymentStatus Status,
    DateTimeOffset ReceivedAt,
    IReadOnlyList<PaymentAllocationDto> Allocations,
    decimal UnappliedAmount,
    Guid? CreatedByUserId,
    Guid? DecidedByUserId,
    DateTimeOffset? DecidedAt,
    string? RejectionReason)
{
    public static PaymentDto From(Payment payment) => new(
        payment.Id,
        payment.CustomerId,
        payment.Amount.Amount,
        payment.Amount.Currency,
        payment.Channel,
        payment.Status,
        payment.ReceivedAt,
        payment.Allocations.OrderBy(a => a.Sequence).Select(a => new PaymentAllocationDto(a.InvoiceId, a.Amount.Amount)).ToList(),
        payment.UnappliedAmount.Amount,
        payment.CreatedByUserId,
        payment.DecidedByUserId,
        payment.DecidedAt,
        payment.RejectionReason);
}

/// <summary>Checker'ın onay kuyruğunda gördüğü özet.</summary>
public sealed record PendingPaymentDto(
    Guid Id,
    Guid CustomerId,
    string CustomerTitle,
    decimal Amount,
    string Currency,
    DateTimeOffset ReceivedAt,
    string CreatedBy);