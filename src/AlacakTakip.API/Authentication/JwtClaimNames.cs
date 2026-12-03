namespace AlacakTakip.API.Authentication;

/// <summary>Token içindeki alan adları. Üretirken ve doğrularken aynı isimler kullanılır.</summary>
public static class JwtClaimNames
{
    public const string Subject = "sub";
    public const string UniqueName = "unique_name";
    public const string TokenId = "jti";
    public const string Role = "role";
}