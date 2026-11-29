using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Models;
using AlacakTakip.Domain.Invoices;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Invoices.Queries;

public sealed record GetInvoicesQuery(
    Guid? CustomerId = null,
    InvoiceStatus? Status = null,
    int Page = 1,
    int PageSize = Paging.DefaultPageSize) : IRequest<PagedResult<InvoiceDto>>;

public sealed class GetInvoicesValidator : AbstractValidator<GetInvoicesQuery>
{
    public GetInvoicesValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
    }
}

public sealed class GetInvoicesHandler(IApplicationDbContext db) : IRequestHandler<GetInvoicesQuery, PagedResult<InvoiceDto>>
{
    public Task<PagedResult<InvoiceDto>> Handle(GetInvoicesQuery request, CancellationToken cancellationToken)
    {
        var query = db.Invoices.AsNoTracking();

        if (request.CustomerId is { } customerId)
            query = query.Where(i => i.CustomerId == customerId);
        if (request.Status is { } status)
            query = query.Where(i => i.Status == status);

        return query
            .OrderBy(i => i.DueDate)
            .ThenBy(i => i.Number)
            .Select(InvoiceProjection.ToDto)
            .ToPagedResultAsync(request.Page, request.PageSize, cancellationToken);
    }
}
