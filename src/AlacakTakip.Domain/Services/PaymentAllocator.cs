using AlacakTakip.Domain.Common;
using AlacakTakip.Domain.Invoices;
using AlacakTakip.Domain.Payments;

namespace AlacakTakip.Domain.Services;

/// <summary>
/// Mahsup kuralı (domain service): tahsilatı carinin açık faturalarına vadesi en eski olandan
/// başlayarak (FIFO) dağıtır. İki aggregate'i (Payment + Invoice) birlikte değiştirdiği için
/// ikisinden birinin içinde değil, ayrı bir domain service'te duruyor.
/// </summary>
public static class PaymentAllocator
{
    /// <returns>Hiçbir faturaya uygulanamayan kalan tutar (avans / fazla ödeme).</returns>
    public static Money Allocate(Payment payment, IEnumerable<Invoice> invoices, DateOnly today)
    {
        // Önce kontrol: aksi halde fatura güncellenip tahsilat tarafında hata alınırsa nesneler yarım değişmiş kalırdı.
        if (payment.Status != PaymentStatus.Completed)
            throw new DomainException("Sadece kesinleşmiş tahsilat faturalara mahsup edilebilir.");

        var openInvoices = invoices
            .Where(i => i.CustomerId == payment.CustomerId && !i.IsFullyPaid)
            .OrderBy(i => i.DueDate)
            .ThenBy(i => i.IssueDate);

        foreach (var invoice in openInvoices)
        {
            var remaining = payment.UnappliedAmount;
            if (remaining.IsZero)
                break;

            if (invoice.Amount.Currency != payment.Amount.Currency)
                continue; // farklı para birimli faturaya otomatik mahsup yapılmaz

            var toApply = Money.Min(remaining, invoice.RemainingAmount);
            invoice.ApplyPayment(toApply, today);
            payment.AddAllocation(invoice.Id, toApply);
        }

        return payment.UnappliedAmount;
    }
}
