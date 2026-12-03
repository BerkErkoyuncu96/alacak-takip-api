namespace AlacakTakip.Application.Reports;

/// <summary>Bir carinin bir para birimindeki açık alacağının vade gruplarına dağılımı.</summary>
public sealed record AgingRowDto(
    Guid CustomerId,
    string CustomerTitle,
    string Currency,
    decimal NotDue,
    decimal Days1To30,
    decimal Days31To60,
    decimal Days61To90,
    decimal Over90,
    decimal TotalOutstanding,
    int OpenInvoiceCount);

/// <summary>Para birimi bazında genel toplam (farklı para birimleri asla toplanmaz).</summary>
public sealed record AgingTotalDto(
    string Currency,
    decimal NotDue,
    decimal Days1To30,
    decimal Days31To60,
    decimal Days61To90,
    decimal Over90,
    decimal TotalOutstanding);

public sealed record AgingReportDto(DateOnly AsOfDate, IReadOnlyList<AgingRowDto> Rows, IReadOnlyList<AgingTotalDto> Totals);