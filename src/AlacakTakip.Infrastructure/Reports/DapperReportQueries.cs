using System.Data;
using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Reports;
using Dapper;

namespace AlacakTakip.Infrastructure.Reports;

/// <summary>
/// Rapor sorguları: Dapper. Parametreli çağrı olduğu için SQL injection'a kapalıdır;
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

    /// <summary>
    /// İki sorgu, tek veritabanı gidiş-dönüşü (QueryMultiple):
    /// 1) Devreden bakiye: dönem başından ÖNCEKİ tüm hareketlerin (borç − alacak) toplamı.
    /// 2) Dönem içi hareketler + yürüyen toplam: SUM() OVER (ORDER BY ...) window function.
    ///    "ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW" açıkça yazılır: varsayılan RANGE çerçevesi
    ///    aynı tarihli satırları tek grup sayar ve hepsine aynı (yanlış) ara bakiyeyi verir; ayrıca daha yavaştır.
    /// </summary>
    private const string StatementSql = """
        SELECT COALESCE(SUM(CASE WHEN Direction = N'Debit' THEN Amount ELSE -Amount END), 0)
        FROM dbo.LedgerEntries
        WHERE CustomerId = @CustomerId
          AND Currency   = @Currency
          AND EntryDate  < @From;

        SELECT
            EntryDate,
            Description,
            Source,
            SourceId,
            CASE WHEN Direction = N'Debit'  THEN Amount ELSE 0 END AS Debit,
            CASE WHEN Direction = N'Credit' THEN Amount ELSE 0 END AS Credit,
            SUM(CASE WHEN Direction = N'Debit' THEN Amount ELSE -Amount END)
                OVER (ORDER BY EntryDate, Id ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW) AS RunningTotal
        FROM dbo.LedgerEntries
        WHERE CustomerId = @CustomerId
          AND Currency   = @Currency
          AND EntryDate >= @From
          AND EntryDate  < @ToExclusive
        ORDER BY EntryDate, Id;
        """;

    public async Task<StatementQueryResult> GetStatementAsync(
        Guid customerId, string currency, DateTimeOffset from, DateTimeOffset toExclusive, CancellationToken cancellationToken)
    {
        var parameters = new DynamicParameters();
        parameters.Add("CustomerId", customerId, DbType.Guid);
        parameters.Add("Currency", currency, DbType.StringFixedLength, size: 3);
        parameters.Add("From", from, DbType.DateTimeOffset);
        parameters.Add("ToExclusive", toExclusive, DbType.DateTimeOffset);

        await using var connection = connectionFactory.Create();
        using var grid = await connection.QueryMultipleAsync(
            new CommandDefinition(StatementSql, parameters, cancellationToken: cancellationToken));

        var openingBalance = await grid.ReadSingleAsync<decimal>();
        var rows = await grid.ReadAsync<StatementRowRecord>();

        return new StatementQueryResult(
            openingBalance,
            rows.Select(r => new StatementRow(
                    r.EntryDate, r.Description, r.Source, r.SourceId, r.Debit, r.Credit, r.RunningTotal))
                .ToList());
    }
}

/// <summary>Aging SP'sinin döndürdüğü satır. Dapper kolon adlarını property adlarıyla eşler.</summary>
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

/// <summary>Ekstre sorgusunun döndürdüğü satır.</summary>
internal sealed class StatementRowRecord
{
    public DateTimeOffset EntryDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public Guid SourceId { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public decimal RunningTotal { get; set; }
}