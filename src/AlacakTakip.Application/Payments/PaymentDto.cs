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
    decimal UnappliedAmount)
{
    public static PaymentDto From(Payment payment) => new(
        payment.Id,
        payment.CustomerId,
        payment.Amount.Amount,
        payment.Amount.Currency,
        payment.Channel,
        payment.Status,
        payment.ReceivedAt,
        payment.Allocations.Select(a => new PaymentAllocationDto(a.InvoiceId, a.Amount.Amount)).ToList(),
        payment.UnappliedAmount.Amount);
}
