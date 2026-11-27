using AlacakTakip.Domain.Common;

namespace AlacakTakip.Domain.Customers;

/// <summary>
/// Cari hesap. Bakiye burada tutulmaz: LedgerEntry (hesap hareketleri) toplamından hesaplanır.
/// </summary>
public sealed class Customer : Entity
{
    public string Title { get; private set; } = null!;
    public string TaxNumber { get; private set; } = null!;
    public string? Iban { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private Customer() { } // EF Core için

    public static Customer Create(string title, string taxNumber, string? iban, DateTimeOffset now)
    {
        var customer = new Customer
        {
            TaxNumber = NormalizeTaxNumber(taxNumber),
            CreatedAt = now
        };
        customer.UpdateDetails(title, iban);
        return customer;
    }

    public void UpdateDetails(string title, string? iban)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 200)
            throw new DomainException("Unvan boş olamaz ve en fazla 200 karakter olabilir.");

        Title = title.Trim();
        Iban = NormalizeIban(iban);
    }

    /// <summary>VKN 10 hane (tüzel), TCKN 11 hane (şahıs).</summary>
    private static string NormalizeTaxNumber(string taxNumber)
    {
        var value = taxNumber?.Trim() ?? string.Empty;
        if (value.Length is not (10 or 11) || !value.All(char.IsAsciiDigit))
            throw new DomainException("Vergi numarası 10 (VKN) veya 11 (TCKN) haneli olmalı.");
        return value;
    }

    /// <summary>TR IBAN: "TR" + 24 rakam = 26 karakter. Boşluklar temizlenir.</summary>
    private static string? NormalizeIban(string? iban)
    {
        if (string.IsNullOrWhiteSpace(iban))
            return null;

        var value = iban.Replace(" ", string.Empty).ToUpperInvariant();
        if (value.Length != 26 || !value.StartsWith("TR") || !value[2..].All(char.IsAsciiDigit))
            throw new DomainException("IBAN 'TR' ile başlayan 26 karakterlik geçerli bir TR IBAN olmalı.");
        return value;
    }
}
