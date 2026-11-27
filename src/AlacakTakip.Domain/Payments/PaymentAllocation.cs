using AlacakTakip.Domain.Common;

namespace AlacakTakip.Domain.Payments;

/// <summary>Mahsup satırı: bir tahsilatın hangi faturaya ne kadar uygulandığı.</summary>
public sealed class PaymentAllocation : Entity
{
    public Guid PaymentId { get; private set; }
    public Guid InvoiceId { get; private set; }
    public Money Amount { get; private set; } = null!;

    private PaymentAllocation() { } // EF Core için

    internal static PaymentAllocation Create(Guid paymentId, Guid invoiceId, Money amount) => new()
    {
        PaymentId = paymentId,
        InvoiceId = invoiceId,
        Amount = amount
    };
}
