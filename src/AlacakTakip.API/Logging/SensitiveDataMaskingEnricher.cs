using System.Text.RegularExpressions;
using Serilog.Core;
using Serilog.Events;

namespace AlacakTakip.API.Logging;

/// <summary>
/// Log olayı herhangi bir çıktıya (konsol, dosya) yazılmadan ÖNCE hassas verileri maskeler.
/// - Parola, token, anahtar: tamamen gizlenir ("***").
/// - IBAN: ilk 4 ve son 4 karakter görünür. Hem "Iban" adlı alanlarda hem serbest metin içinde yakalanır.
/// - Vergi numarası (VKN/TCKN): son 2 hane görünür.
/// Destructure edilmiş nesnelerin (ör. {@Request}) içindeki alanlara da iner.
/// </summary>
public sealed partial class SensitiveDataMaskingEnricher : ILogEventEnricher
{
    private const string Hidden = "***";

    private static readonly HashSet<string> SecretNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Password", "PasswordHash", "RefreshToken", "AccessToken", "Token", "Authorization", "SigningKey"
    };

    [GeneratedRegex(@"TR\d{2}(?:\s?\d{4}){5}\s?\d{2}", RegexOptions.IgnoreCase)]
    private static partial Regex IbanPattern();

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        foreach (var (name, value) in logEvent.Properties.ToList())
        {
            var masked = Mask(name, value);
            if (!ReferenceEquals(masked, value))
                logEvent.AddOrUpdateProperty(new LogEventProperty(name, masked));
        }
    }

    private static LogEventPropertyValue Mask(string name, LogEventPropertyValue value) => value switch
    {
        ScalarValue { Value: string } when SecretNames.Contains(name)
            => new ScalarValue(Hidden),
        ScalarValue { Value: string s } when name.Contains("Iban", StringComparison.OrdinalIgnoreCase)
            => new ScalarValue(MaskIban(s)),
        ScalarValue { Value: string s } when name.Contains("TaxNumber", StringComparison.OrdinalIgnoreCase)
            => new ScalarValue(MaskTail(s, visible: 2)),
        ScalarValue { Value: string s } when IbanPattern().IsMatch(s)
            => new ScalarValue(IbanPattern().Replace(s, m => MaskIban(m.Value))),
        StructureValue structure
            => new StructureValue(structure.Properties.Select(p => new LogEventProperty(p.Name, Mask(p.Name, p.Value))), structure.TypeTag),
        SequenceValue sequence
            => new SequenceValue(sequence.Elements.Select(e => Mask(name, e))),
        _ => value
    };

    private static string MaskIban(string iban)
    {
        var compact = iban.Replace(" ", string.Empty).ToUpperInvariant();
        return compact.Length <= 8
            ? new string('*', compact.Length)
            : compact[..4] + new string('*', compact.Length - 8) + compact[^4..];
    }

    private static string MaskTail(string value, int visible) =>
        value.Length <= visible
            ? new string('*', value.Length)
            : new string('*', value.Length - visible) + value[^visible..];
}