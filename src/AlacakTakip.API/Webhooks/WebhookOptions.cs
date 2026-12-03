using System.Text;

namespace AlacakTakip.API.Webhooks;

public sealed class WebhookOptions
{
    public const string SectionName = "Webhooks:PaymentProvider";

    /// <summary>Sağlayıcının adı; (Provider, EventId) ikilisi unique tutulur.</summary>
    public string Provider { get; set; } = "demo-pay";

    /// <summary>Sağlayıcıyla paylaşılan gizli anahtar. SADECE user-secrets / ortam değişkeni.</summary>
    public string Secret { get; set; } = string.Empty;

    /// <summary>Zaman damgası bu kadar saniyeden eski ya da ileri ise istek reddedilir (replay koruması).</summary>
    public int ToleranceSeconds { get; set; } = 300;

    public void Validate()
    {
        if (Encoding.UTF8.GetByteCount(Secret) < 32)
            throw new InvalidOperationException(
                "Webhooks:PaymentProvider:Secret en az 32 byte olmalı. 'Kullanıcı Gizli Anahtarlarını Yönet' ile tanımlayın.");
    }
}