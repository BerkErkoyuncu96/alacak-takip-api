namespace AlacakTakip.Domain.Common;

/// <summary>
/// Tutar + para birimi. Value object: kimliği yok, değeriyle karşılaştırılır, değişmez.
/// Kuruşa (2 hane) yuvarlanır ve farklı para birimleri arasında işlem yapılmasını engeller.
/// </summary>
public sealed record Money
{
    public decimal Amount { get; }
    public string Currency { get; }

    public Money(decimal amount, string currency)
    {
        if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length != 3)
            throw new DomainException("Para birimi 3 harfli ISO kodu olmalı (TRY, USD, EUR).");

        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        Currency = currency.Trim().ToUpperInvariant();
    }

    public static Money Zero(string currency) => new(0m, currency);
    public static Money Try(decimal amount) => new(amount, "TRY");

    public bool IsZero => Amount == 0m;
    public bool IsPositive => Amount > 0m;

    public Money Add(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount + other.Amount, Currency);
    }

    public Money Subtract(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount - other.Amount, Currency);
    }

    public static Money Min(Money left, Money right)
    {
        left.EnsureSameCurrency(right);
        return left.Amount <= right.Amount ? left : right;
    }

    public static Money operator +(Money left, Money right) => left.Add(right);
    public static Money operator -(Money left, Money right) => left.Subtract(right);

    public static bool operator >(Money left, Money right)
    {
        left.EnsureSameCurrency(right);
        return left.Amount > right.Amount;
    }

    public static bool operator <(Money left, Money right)
    {
        left.EnsureSameCurrency(right);
        return left.Amount < right.Amount;
    }

    public static bool operator >=(Money left, Money right) => !(left < right);
    public static bool operator <=(Money left, Money right) => !(left > right);

    private void EnsureSameCurrency(Money other)
    {
        if (Currency != other.Currency)
            throw new DomainException($"Farklı para birimleri ({Currency}, {other.Currency}) arasında işlem yapılamaz.");
    }

    public override string ToString() => $"{Amount:N2} {Currency}";
}
