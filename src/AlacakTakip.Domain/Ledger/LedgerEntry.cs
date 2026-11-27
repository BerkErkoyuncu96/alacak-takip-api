using AlacakTakip.Domain.Common;
using AlacakTakip.Domain.Invoices;
using AlacakTakip.Domain.Payments;

namespace AlacakTakip.Domain.Ledger;

/// <summary>
/// Cari hesap hareketi. DEĞİŞMEZ: oluşturulduktan sonra güncellenmez ve silinmez.
/// Hata düzeltmesi ters kayıtla (Reverse) yapılır; böylece geçmiş her zaman denetlenebilir kalır.
/// Cari bakiye = Σ Debit − Σ Credit.
/// </summary>
public sealed class LedgerEntry : Entity
{
    public Guid CustomerId { get; private set; }
    public DateTimeOffset EntryDate { get; private set; }
    public LedgerDirection Direction { get; private set; }
    public Money Amount { get; private set; } = null!;
    public LedgerSource Source { get; private set; }
    public Guid SourceId { get; private set; }
    public string Description { get; private set; } = null!;

    private LedgerEntry() { } // EF Core için

    public static LedgerEntry ForInvoice(Invoice invoice, DateTimeOffset now) => new()
    {
        CustomerId = invoice.CustomerId,
        EntryDate = now,
        Direction = LedgerDirection.Debit,
        Amount = invoice.Amount,
        Source = LedgerSource.Invoice,
        SourceId = invoice.Id,
        Description = $"Fatura {invoice.Number}"
    };

    public static LedgerEntry ForPayment(Payment payment, DateTimeOffset now)
    {
        if (payment.Status != PaymentStatus.Completed)
            throw new DomainException("Kesinleşmemiş tahsilat hesaba işlenemez.");

        return new LedgerEntry
        {
            CustomerId = payment.CustomerId,
            EntryDate = now,
            Direction = LedgerDirection.Credit,
            Amount = payment.Amount,
            Source = LedgerSource.Payment,
            SourceId = payment.Id,
            Description = $"Tahsilat ({payment.Channel})"
        };
    }

    public static LedgerEntry Reverse(LedgerEntry original, DateTimeOffset now, string reason)
    {
        if (original.Source == LedgerSource.Reversal)
            throw new DomainException("Ters kaydın ters kaydı yapılamaz.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("Ters kayıt için açıklama zorunlu.");

        return new LedgerEntry
        {
            CustomerId = original.CustomerId,
            EntryDate = now,
            Direction = original.Direction == LedgerDirection.Debit ? LedgerDirection.Credit : LedgerDirection.Debit,
            Amount = original.Amount,
            Source = LedgerSource.Reversal,
            SourceId = original.Id,
            Description = $"Ters kayıt: {reason.Trim()}"
        };
    }
}
