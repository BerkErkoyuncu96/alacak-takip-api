using System.Security.Cryptography;
using System.Text;

namespace AlacakTakip.API.Webhooks;

public enum WebhookVerificationResult
{
    Valid,
    MissingHeaders,
    InvalidTimestamp,
    Expired,
    InvalidSignature
}

/// <summary>
/// İmza = "sha256=" + hex(HMAC-SHA256(secret, "{timestamp}.{ham gövde}")).
/// - Gövdenin tek karakteri değişse imza tutmaz (bütünlük).
/// - Gizli anahtarı bilmeyen geçerli imza üretemez (kimlik).
/// - Zaman damgası imzanın içinde: eski bir isteği tekrar oynatmak için damgayı değiştiren saldırgan imzayı bozar (replay).
/// Bu şema Stripe, GitHub gibi sağlayıcıların kullandığıyla aynı mantıktadır.
/// </summary>
public sealed class WebhookSignatureVerifier(WebhookOptions options, TimeProvider time)
{
    private const string Prefix = "sha256=";

    public WebhookVerificationResult Verify(string? signatureHeader, string? timestampHeader, string rawBody)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader) || string.IsNullOrWhiteSpace(timestampHeader))
            return WebhookVerificationResult.MissingHeaders;

        if (!long.TryParse(timestampHeader, out var timestamp))
            return WebhookVerificationResult.InvalidTimestamp;

        var ageSeconds = time.GetUtcNow().ToUnixTimeSeconds() - timestamp;
        if (Math.Abs(ageSeconds) > options.ToleranceSeconds)
            return WebhookVerificationResult.Expired;

        var expected = ComputeSignature(options.Secret, timestamp, rawBody);

        // Sabit süreli karşılaştırma: kaçıncı karakterde farklılaştığı yanıt süresinden anlaşılamaz.
        var isValid = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(signatureHeader.Trim()));

        return isValid ? WebhookVerificationResult.Valid : WebhookVerificationResult.InvalidSignature;
    }

    public static string ComputeSignature(string secret, long timestamp, string rawBody)
    {
        var hash = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(secret),
            Encoding.UTF8.GetBytes($"{timestamp}.{rawBody}"));
        return Prefix + Convert.ToHexStringLower(hash);
    }
}