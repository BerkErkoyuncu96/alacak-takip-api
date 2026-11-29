using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Invoices.Queries;

public sealed record GetInvoiceByIdQuery(Guid Id) : IRequest<InvoiceDto>;

public sealed class GetInvoiceByIdHandler(IApplicationDbContext db) : IRequestHandler<GetInvoiceByIdQuery, InvoiceDto>
{
    public async Task<InvoiceDto> Handle(GetInvoiceByIdQuery request, CancellationToken cancellationToken) =>
        await db.Invoices
            .AsNoTracking()
            .Where(i => i.Id == request.Id)
            .Select(InvoiceProjection.ToDto)
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Fatura", request.Id);
}
