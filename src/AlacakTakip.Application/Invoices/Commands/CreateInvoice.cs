using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Exceptions;
using AlacakTakip.Domain.Common;
using AlacakTakip.Domain.Invoices;
using AlacakTakip.Domain.Ledger;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Invoices.Commands;

public sealed record CreateInvoiceCommand(
    Guid CustomerId,
    string Number,
    decimal Amount,
    string Currency,
    DateOnly IssueDate,
    DateOnly DueDate) : IRequest<Guid>;

public sealed class CreateInvoiceValidator : AbstractValidator<CreateInvoiceCommand>
{
    public CreateInvoiceValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.Number).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.DueDate).GreaterThanOrEqualTo(x => x.IssueDate)
            .WithMessage("Vade tarihi kesim tarihinden önce olamaz.");
    }
}

public sealed class CreateInvoiceHandler(IApplicationDbContext db, IReportCache reportCache, TimeProvider time)
    : IRequestHandler<CreateInvoiceCommand, Guid>
{
    public async Task<Guid> Handle(CreateInvoiceCommand request, CancellationToken cancellationToken)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == request.CustomerId, cancellationToken))
            throw new NotFoundException("Cari", request.CustomerId);

        var number = request.Number.Trim();
        if (await db.Invoices.AnyAsync(i => i.CustomerId == request.CustomerId && i.Number == number, cancellationToken))
            throw new ConflictException($"Bu caride {number} numaralı fatura zaten var.");

        var now = time.GetUtcNow();
        var invoice = Invoice.Create(
            request.CustomerId, number, new Money(request.Amount, request.Currency), request.IssueDate, request.DueDate);
        invoice.RefreshStatus(DateOnly.FromDateTime(now.UtcDateTime)); // geçmiş vadeli fatura doğrudan "Gecikti" olur

        // Fatura ve cariye borç kaydı aynı SaveChanges'ta yazılır: EF bunları tek transaction'da gönderir.
        db.Invoices.Add(invoice);
        db.LedgerEntries.Add(LedgerEntry.ForInvoice(invoice, now));
        await db.SaveChangesAsync(cancellationToken);

        // Kayıt kesinleştikten SONRA: aging raporu ve bu carinin ekstreleri artık eski.
        await reportCache.InvalidateAsync(request.CustomerId);

        return invoice.Id;
    }
}