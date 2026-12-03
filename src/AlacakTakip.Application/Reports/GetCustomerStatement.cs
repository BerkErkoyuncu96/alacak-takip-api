using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Exceptions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Reports;

/// <param name="From">Dönem başı. Boşsa içinde bulunulan ayın ilk günü.</param>
/// <param name="To">Dönem sonu (dahil). Boşsa bugün.</param>
public sealed record GetCustomerStatementQuery(Guid CustomerId, DateOnly? From = null, DateOnly? To = null, string Currency = "TRY")
    : IRequest<CustomerStatementDto>;

public sealed class GetCustomerStatementValidator : AbstractValidator<GetCustomerStatementQuery>
{
    public GetCustomerStatementValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x)
            .Must(x => x.From is null || x.To is null || x.From <= x.To)
            .WithName("To")
            .WithMessage("Dönem sonu, dönem başından önce olamaz.");
        RuleFor(x => x)
            .Must(x => x.From is null || x.To is null || x.To.Value.DayNumber - x.From.Value.DayNumber <= 366)
            .WithName("To")
            .WithMessage("Ekstre en fazla 1 yıllık dönem için alınabilir.");
    }
}

/// <summary>
/// Hesap ekstresi. Bakiye bir kolondan okunmaz; ledger hareketlerinden hesaplanır:
/// devreden bakiye (dönem öncesi hareketlerin toplamı) + her satırın yürüyen toplamı.
/// Sonuç cari bazında önbelleğe alınır; caride yeni hareket olunca geçersiz kılınır.
/// Not: Gün sınırları UTC'ye göredir.
/// </summary>
public sealed class GetCustomerStatementHandler(
    IApplicationDbContext db,
    IReportQueries reports,
    IReportCache cache,
    TimeProvider time) : IRequestHandler<GetCustomerStatementQuery, CustomerStatementDto>
{
    public Task<CustomerStatementDto> Handle(GetCustomerStatementQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var to = request.To ?? today;
        var from = request.From ?? new DateOnly(to.Year, to.Month, 1);
        var currency = request.Currency.Trim().ToUpperInvariant();

        var variant = $"{from:O}:{to:O}:{currency}";

        return cache.GetOrCreateAsync(ReportCacheScope.Statement(request.CustomerId), variant, async token =>
        {
            // 404 durumunda exception fırlatılır ve sonuç önbelleğe yazılmaz.
            var customerTitle = await db.Customers
                .AsNoTracking()
                .Where(c => c.Id == request.CustomerId)
                .Select(c => c.Title)
                .FirstOrDefaultAsync(token)
                ?? throw new NotFoundException("Cari", request.CustomerId);

            var result = await reports.GetStatementAsync(
                request.CustomerId, currency, ToUtcStartOfDay(from), ToUtcStartOfDay(to.AddDays(1)), token);

            var lines = result.Rows
                .Select(r => new StatementLineDto(
                    r.EntryDate, r.Description, r.Source, r.SourceId,
                    r.Debit, r.Credit,
                    Balance: result.OpeningBalance + r.RunningTotal))
                .ToList();

            var totalDebit = lines.Sum(l => l.Debit);
            var totalCredit = lines.Sum(l => l.Credit);

            return new CustomerStatementDto(
                request.CustomerId, customerTitle, currency, from, to,
                result.OpeningBalance, totalDebit, totalCredit,
                ClosingBalance: result.OpeningBalance + totalDebit - totalCredit,
                lines);
        }, cancellationToken);
    }

    private static DateTimeOffset ToUtcStartOfDay(DateOnly date) =>
        new(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
}