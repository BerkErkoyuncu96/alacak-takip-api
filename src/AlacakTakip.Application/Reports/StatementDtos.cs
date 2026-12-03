namespace AlacakTakip.Application.Reports;

/// <summary>Ekstrede bir satır. Balance: bu satırdan SONRAKİ bakiye (borç − alacak).</summary>
public sealed record StatementLineDto(
    DateTimeOffset EntryDate,
    string Description,
    string Source,
    Guid SourceId,
    decimal Debit,
    decimal Credit,
    decimal Balance);

public sealed record CustomerStatementDto(
    Guid CustomerId,
    string CustomerTitle,
    string Currency,
    DateOnly From,
    DateOnly To,
    decimal OpeningBalance,
    decimal TotalDebit,
    decimal TotalCredit,
    decimal ClosingBalance,
    IReadOnlyList<StatementLineDto> Lines);

/// <summary>Veritabanından gelen ham ekstre verisi: dönem başı bakiyesi + dönem içi hareketler.</summary>
public sealed record StatementQueryResult(decimal OpeningBalance, IReadOnlyList<StatementRow> Rows);

/// <param name="RunningTotal">Dönem başından bu satıra kadar (borç − alacak) toplamı; devreden bakiye hariç.</param>
public sealed record StatementRow(
    DateTimeOffset EntryDate,
    string Description,
    string Source,
    Guid SourceId,
    decimal Debit,
    decimal Credit,
    decimal RunningTotal);