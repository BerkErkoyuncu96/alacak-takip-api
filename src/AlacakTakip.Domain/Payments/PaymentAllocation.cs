using AlacakTakip.Domain.Common;

namespace AlacakTakip.Domain.Payments;

/// <summary>Mahsup satırı: bir tahsilatın hangi faturaya ne kadar uygulandığı.</summary>
public sealed class PaymentAllocation : Entity
{
    public Guid PaymentId { get; private set; }
    public Guid InvoiceId { get; private set; }
    public Money Amount { get; private set; } = null!;

    /// <summary>
    /// Mahsubun yapıldığı sıra (1, 2, 3...). FIFO dağıtımın hangi sırayla yapıldığını kalıcı olarak saklar;
    /// API yanıtı ve hesap ekstresi her zaman aynı sırayla döner.
    /// </summary>
    public int Sequence { get; private set; }

    private PaymentAllocation() { } // EF Core için

    internal static PaymentAllocation Create(Guid paymentId, Guid invoiceId, Money amount, int sequence) => new()
    {
        PaymentId = paymentId,
        InvoiceId = invoiceId,
        Amount = amount,
        Sequence = sequence
    };
}