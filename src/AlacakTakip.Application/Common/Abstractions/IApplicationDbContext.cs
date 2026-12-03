using AlacakTakip.Domain.Customers;
using AlacakTakip.Domain.Invoices;
using AlacakTakip.Domain.Ledger;
using AlacakTakip.Domain.Payments;
using AlacakTakip.Domain.Users;
using AlacakTakip.Domain.Webhooks;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Common.Abstractions;

/// <summary>
/// Application katmanının veritabanından beklediği sözleşme. Infrastructure'daki AppDbContext bunu uygular.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<Customer> Customers { get; }
    DbSet<Invoice> Invoices { get; }
    DbSet<Payment> Payments { get; }
    DbSet<LedgerEntry> LedgerEntries { get; }
    DbSet<User> Users { get; }
    DbSet<WebhookEvent> WebhookEvents { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}