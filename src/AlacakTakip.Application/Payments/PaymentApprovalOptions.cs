using AlacakTakip.Domain.Common;

namespace AlacakTakip.Application.Payments;

/// <summary>
/// Para birimi başına onay eşiği. Eşik ve üstü manuel tahsilat ikinci onaya düşer.
/// Tanımlı olmayan para birimi her zaman onaya düşer (güvenli varsayılan).
/// </summary>
public sealed class PaymentApprovalOptions
{
    public const string SectionName = "PaymentApproval";

    public Dictionary<string, decimal> Thresholds { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public bool RequiresApproval(Money amount) =>
        !Thresholds.TryGetValue(amount.Currency, out var threshold) || amount.Amount >= threshold;
}