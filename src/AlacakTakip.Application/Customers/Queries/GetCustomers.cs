using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Models;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Customers.Queries;

public sealed record GetCustomersQuery(int Page = 1, int PageSize = Paging.DefaultPageSize, string? Search = null)
    : IRequest<PagedResult<CustomerListItemDto>>;

public sealed class GetCustomersValidator : AbstractValidator<GetCustomersQuery>
{
    public GetCustomersValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
        RuleFor(x => x.Search).MaximumLength(200);
    }
}

public sealed class GetCustomersHandler(IApplicationDbContext db)
    : IRequestHandler<GetCustomersQuery, PagedResult<CustomerListItemDto>>
{
    public Task<PagedResult<CustomerListItemDto>> Handle(GetCustomersQuery request, CancellationToken cancellationToken)
    {
        var query = db.Customers.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(c => c.Title.Contains(search) || c.TaxNumber.StartsWith(search));
        }

        return query
            .OrderBy(c => c.Title)
            .Select(c => new CustomerListItemDto(c.Id, c.Title, c.TaxNumber, c.Iban, c.CreatedAt))
            .ToPagedResultAsync(request.Page, request.PageSize, cancellationToken);
    }
}
