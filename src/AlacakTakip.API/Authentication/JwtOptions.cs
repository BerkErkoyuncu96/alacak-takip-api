using System.Text;

namespace AlacakTakip.API.Authentication;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "AlacakTakip";
    public string Audience { get; set; } = "AlacakTakip.Api";
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;

    public void Validate()
    {
        if (Encoding.UTF8.GetByteCount(SigningKey) < 32)
            throw new InvalidOperationException(
                "Jwt:SigningKey en az 32 byte olmalı. 'Kullanıcı Gizli Anahtarlarını Yönet' ile tanımlayın.");
    }
}