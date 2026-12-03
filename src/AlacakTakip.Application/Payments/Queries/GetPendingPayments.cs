using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Models;
using AlacakTakip.Domain.Payments;
using FluentValidation;
using MediatR;

namespace AlacakTakip.Application.Payments.Queries;

public sealed record GetPendingPaymentsQuery(int Page = 1, int PageSize = Paging.DefaultPageSize)
    : IRequest<PagedResult<PendingPaymentDto>>;

public sealed class GetPendingPaymentsValidator : AbstractValidator<GetPendingPaymentsQuery>
{
    public GetPendingPaymentsValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
    }
}

/// <summary>Onay kuyruğu: en eski bekleyen tahsilat en üstte.</summary>
public sealed class GetPendingPaymentsHandler(IApplicationDbContext db)
    : IRequestHandler<GetPendingPaymentsQuery, PagedResult<PendingPaymentDto>>
{
    public Task<PagedResult<PendingPaymentDto>> Handle(GetPendingPaymentsQuery request, CancellationToken cancellationToken)
    {
        var query =
            from p in db.Payments
            where p.Status == PaymentStatus.PendingApproval
            join c in db.Customers on p.CustomerId equals c.Id
            join u in db.Users on p.CreatedByUserId equals u.Id
            orderby p.ReceivedAt
            select new PendingPaymentDto(p.Id, p.CustomerId, c.Title, p.Amount.Amount, p.Amount.Currency, p.ReceivedAt, u.Username);

        return query.ToPagedResultAsync(request.Page, request.PageSize, cancellationToken);
    }
}