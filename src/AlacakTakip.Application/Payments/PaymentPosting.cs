using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Domain.Invoices;
using AlacakTakip.Domain.Ledger;
using AlacakTakip.Domain.Payments;
using AlacakTakip.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Payments;

/// <summary>
/// Kesinleşmiş tahsilatı muhasebeleştirir: açık faturalara FIFO mahsup + cariye alacak kaydı.
/// Hem anında kesinleşen tahsilatta hem de onay sonrasında aynı kod çalışır.
/// SaveChanges çağırmaz; çağıran handler tek transaction'da kaydeder.
/// </summary>
internal static class PaymentPosting
{
    public static async Task PostAsync(
        IApplicationDbContext db, Payment payment, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var openInvoices = await db.Invoices
            .Where(i => i.CustomerId == payment.CustomerId && i.Status != InvoiceStatus.Paid)
            .ToListAsync(cancellationToken);

        PaymentAllocator.Allocate(payment, openInvoices, DateOnly.FromDateTime(now.UtcDateTime));
        db.LedgerEntries.Add(LedgerEntry.ForPayment(payment, now));
    }
}