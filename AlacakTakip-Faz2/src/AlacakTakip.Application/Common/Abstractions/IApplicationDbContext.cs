using AlacakTakip.Domain.Customers;
using AlacakTakip.Domain.Invoices;
using AlacakTakip.Domain.Ledger;
using AlacakTakip.Domain.Payments;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Common.Abstractions;

/// <summary>
/// Application katmanının veritabanından beklediği sözleşme. Infrastructure'daki AppDbContext bunu uygular.
/// Her entity için ayrı repository yazmak yerine bu arayüzü kullanıyoruz: DbSet zaten bir repository,
/// DbContext zaten bir unit of work. Ekstra katman burada sadece boilerplate üretirdi.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<Customer> Customers { get; }
    DbSet<Invoice> Invoices { get; }
    DbSet<Payment> Payments { get; }
    DbSet<LedgerEntry> LedgerEntries { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
