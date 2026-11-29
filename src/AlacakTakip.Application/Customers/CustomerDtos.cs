namespace AlacakTakip.Application.Customers;

public sealed record CustomerListItemDto(Guid Id, string Title, string TaxNumber, string? Iban, DateTimeOffset CreatedAt);

/// <summary>Para birimi başına bakiye. Bakiye = Borç (fatura) − Alacak (tahsilat).</summary>
public sealed record CustomerBalanceDto(string Currency, decimal TotalDebit, decimal TotalCredit, decimal Balance);

public sealed record CustomerDetailDto(
    Guid Id,
    string Title,
    string TaxNumber,
    string? Iban,
    DateTimeOffset CreatedAt,
    IReadOnlyList<CustomerBalanceDto> Balances);
