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
}