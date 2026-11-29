using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Exceptions;
using AlacakTakip.Domain.Ledger;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Customers.Queries;

public sealed record GetCustomerByIdQuery(Guid Id) : IRequest<CustomerDetailDto>;

public sealed class GetCustomerByIdHandler(IApplicationDbContext db)
    : IRequestHandler<GetCustomerByIdQuery, CustomerDetailDto>
{
    public async Task<CustomerDetailDto> Handle(GetCustomerByIdQuery request, CancellationToken cancellationToken)
    {
        var customer = await db.Customers
            .AsNoTracking()
            .Where(c => c.Id == request.Id)
            .Select(c => new { c.Id, c.Title, c.TaxNumber, c.Iban, c.CreatedAt })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Cari", request.Id);

        // Bakiye bir kolondan okunmaz; hesap hareketlerinden (ledger) SQL tarafında toplanarak hesaplanır.
        var totals = await db.LedgerEntries
            .AsNoTracking()
            .Where(e => e.CustomerId == request.Id)
            .GroupBy(e => new { e.Amount.Currency, e.Direction })
            .Select(g => new { g.Key.Currency, g.Key.Direction, Total = g.Sum(e => e.Amount.Amount) })
            .ToListAsync(cancellationToken);

        var balances = totals
            .GroupBy(t => t.Currency)
            .Select(g =>
            {
                var debit = g.Where(t => t.Direction == LedgerDirection.Debit).Sum(t => t.Total);
                var credit = g.Where(t => t.Direction == LedgerDirection.Credit).Sum(t => t.Total);
                return new CustomerBalanceDto(g.Key, debit, credit, debit - credit);
            })
            .OrderBy(b => b.Currency)
            .ToList();

        return new CustomerDetailDto(customer.Id, customer.Title, customer.TaxNumber, customer.Iban, customer.CreatedAt, balances);
    }
}
