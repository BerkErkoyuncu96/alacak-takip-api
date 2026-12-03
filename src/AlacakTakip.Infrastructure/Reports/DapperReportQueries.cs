using System.Data;
using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Reports;
using Dapper;

namespace AlacakTakip.Infrastructure.Reports;

/// <summary>
/// Rapor sorguları: stored procedure + Dapper. Parametreli çağrı olduğu için SQL injection'a kapalıdır;
/// kullanıcıdan gelen değer hiçbir zaman SQL metnine eklenmez.
/// </summary>
internal sealed class DapperReportQueries(SqlConnectionFactory connectionFactory) : IReportQueries
{
    public async Task<IReadOnlyList<AgingRowDto>> GetAgingAsync(
        DateOnly asOfDate, Guid? customerId, string? currency, CancellationToken cancellationToken)
    {
        var parameters = new DynamicParameters();
        parameters.Add("AsOfDate", asOfDate.ToDateTime(TimeOnly.MinValue), DbType.Date);
        parameters.Add("CustomerId", customerId, DbType.Guid);
        parameters.Add("Currency", currency, DbType.StringFixedLength, size: 3);

        await using var connection = connectionFactory.Create();
        var rows = await connection.QueryAsync<AgingRow>(new CommandDefinition(
            "dbo.usp_GetAgingReport",
            parameters,
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken));

        return rows
            .Select(r => new AgingRowDto(
                r.CustomerId, r.CustomerTitle, r.Currency,
                r.NotDue, r.Days1To30, r.Days31To60, r.Days61To90, r.Over90,
                r.TotalOutstanding, r.OpenInvoiceCount))
            .ToList();
    }
}

/// <summary>SP'nin döndürdüğü satır. Dapper kolon adlarını property adlarıyla eşler.</summary>
internal sealed class AgingRow
{
    public Guid CustomerId { get; set; }
    public string CustomerTitle { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public decimal NotDue { get; set; }
    public decimal Days1To30 { get; set; }
    public decimal Days31To60 { get; set; }
    public decimal Days61To90 { get; set; }
    public decimal Over90 { get; set; }
    public decimal TotalOutstanding { get; set; }
    public int OpenInvoiceCount { get; set; }
}