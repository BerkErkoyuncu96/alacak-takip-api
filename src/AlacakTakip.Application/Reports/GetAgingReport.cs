using AlacakTakip.Application.Common.Abstractions;
using FluentValidation;
using MediatR;

namespace AlacakTakip.Application.Reports;

/// <param name="AsOfDate">Hangi güne göre yaşlandırılacağı. Boşsa bugün.</param>
public sealed record GetAgingReportQuery(DateOnly? AsOfDate = null, Guid? CustomerId = null, string? Currency = null)
    : IRequest<AgingReportDto>;

public sealed class GetAgingReportValidator : AbstractValidator<GetAgingReportQuery>
{
    public GetAgingReportValidator()
    {
        RuleFor(x => x.Currency).Length(3).When(x => !string.IsNullOrWhiteSpace(x.Currency));
    }
}

public sealed class GetAgingReportHandler(IReportQueries reports, IReportCache cache, TimeProvider time)
    : IRequestHandler<GetAgingReportQuery, AgingReportDto>
{
    public Task<AgingReportDto> Handle(GetAgingReportQuery request, CancellationToken cancellationToken)
    {
        var asOfDate = request.AsOfDate ?? DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var currency = string.IsNullOrWhiteSpace(request.Currency) ? null : request.Currency.Trim().ToUpperInvariant();

        // Aynı parametreler = aynı önbellek anahtarı. Tarih anahtarın içinde: gün değişince rapor kendiliğinden yenilenir.
        var variant = $"{asOfDate:O}:{request.CustomerId?.ToString("N") ?? "all"}:{currency ?? "all"}";

        return cache.GetOrCreateAsync(ReportCacheScope.Aging, variant, async token =>
        {
            var rows = await reports.GetAgingAsync(asOfDate, request.CustomerId, currency, token);

            var totals = rows
                .GroupBy(r => r.Currency)
                .Select(g => new AgingTotalDto(
                    g.Key,
                    g.Sum(r => r.NotDue),
                    g.Sum(r => r.Days1To30),
                    g.Sum(r => r.Days31To60),
                    g.Sum(r => r.Days61To90),
                    g.Sum(r => r.Over90),
                    g.Sum(r => r.TotalOutstanding)))
                .OrderBy(t => t.Currency)
                .ToList();

            return new AgingReportDto(asOfDate, rows, totals);
        }, cancellationToken);
    }
}