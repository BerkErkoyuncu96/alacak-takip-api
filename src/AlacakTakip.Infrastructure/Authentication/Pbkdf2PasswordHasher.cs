using System.Security.Cryptography;
using AlacakTakip.Application.Common.Abstractions;

namespace AlacakTakip.Infrastructure.Authentication;

/// <summary>
/// PBKDF2-HMAC-SHA512, 210.000 tur (OWASP önerisi). Her parolaya rastgele salt verilir;
/// aynı parolayı kullanan iki kullanıcının özeti bile farklı olur.
/// Saklanan biçim: "PBKDF2-SHA512$tur$salt$özet" — ileride tur sayısı artırılsa eski özetler doğrulanmaya devam eder.
/// </summary>
internal sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const string Prefix = "PBKDF2-SHA512";
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 210_000;
    private static readonly HashAlgorithmName Algorithm = HashAlgorithmName.SHA512;

    public string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, Algorithm, HashSize);
        return $"{Prefix}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string passwordHash)
    {
        var parts = passwordHash.Split('$');
        if (parts.Length != 4 || parts[0] != Prefix || !int.TryParse(parts[1], out var iterations))
            return false;

        var salt = Convert.FromBase64String(parts[2]);
        var expected = Convert.FromBase64String(parts[3]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, Algorithm, expected.Length);

        // Sabit süreli karşılaştırma: kaçıncı byte'ta farklılaştığı süreden anlaşılamaz.
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}