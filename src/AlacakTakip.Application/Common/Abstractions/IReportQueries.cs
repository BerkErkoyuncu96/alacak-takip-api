using AlacakTakip.Application.Reports;

namespace AlacakTakip.Application.Common.Abstractions;

/// <summary>
/// Rapor sorguları (CQRS okuma tarafı). EF yerine doğrudan SQL / stored procedure çalıştırır.
/// Application katmanı nasıl çalıştırıldığını bilmez; Infrastructure Dapper ile uygular.
/// </summary>
public interface IReportQueries
{
    Task<IReadOnlyList<AgingRowDto>> GetAgingAsync(
        DateOnly asOfDate, Guid? customerId, string? currency, CancellationToken cancellationToken);

    /// <param name="from">Dönem başı (dahil).</param>
    /// <param name="toExclusive">Dönem sonu (hariç): "31 Aralık dahil" = "1 Ocak hariç".</param>
    Task<StatementQueryResult> GetStatementAsync(
        Guid customerId, string currency, DateTimeOffset from, DateTimeOffset toExclusive, CancellationToken cancellationToken);
}