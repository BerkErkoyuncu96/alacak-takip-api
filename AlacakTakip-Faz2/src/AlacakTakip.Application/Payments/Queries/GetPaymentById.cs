using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Payments.Queries;

public sealed record GetPaymentByIdQuery(Guid Id) : IRequest<PaymentDto>;

public sealed class GetPaymentByIdHandler(IApplicationDbContext db) : IRequestHandler<GetPaymentByIdQuery, PaymentDto>
{
    public async Task<PaymentDto> Handle(GetPaymentByIdQuery request, CancellationToken cancellationToken)
    {
        var payment = await db.Payments
            .AsNoTracking()
            .Include(p => p.Allocations)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new NotFoundException("Tahsilat", request.Id);

        return PaymentDto.From(payment);
    }
}
