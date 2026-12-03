using AlacakTakip.Domain.Common;

namespace AlacakTakip.Domain.Users;

public sealed class User : Entity
{
    private readonly List<RefreshToken> _refreshTokens = [];

    public string Username { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public UserRole Role { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyCollection<RefreshToken> RefreshTokens => _refreshTokens.AsReadOnly();

    private User() { } // EF Core için

    public static User Create(string username, string passwordHash, UserRole role, DateTimeOffset now)
    {
        var normalized = username?.Trim().ToLowerInvariant() ?? string.Empty;
        if (normalized.Length is < 3 or > 50 || !normalized.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-'))
            throw new DomainException("Kullanıcı adı 3-50 karakter olmalı; harf, rakam, '.', '_' veya '-' içerebilir.");
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainException("Parola özeti boş olamaz.");

        return new User
        {
            Username = normalized,
            PasswordHash = passwordHash,
            Role = role,
            CreatedAt = now
        };
    }

    /// <summary>Yeni refresh token verir; süresi dolmuş eski kayıtları temizler.</summary>
    public RefreshToken IssueRefreshToken(string tokenHash, DateTimeOffset now, TimeSpan lifetime)
    {
        _refreshTokens.RemoveAll(t => t.ExpiresAt <= now);

        var token = RefreshToken.Create(Id, tokenHash, now, now + lifetime);
        _refreshTokens.Add(token);
        return token;
    }

    /// <summary>Tüm açık oturumları kapatır (çalınmış token şüphesinde kullanılır).</summary>
    public void RevokeAllRefreshTokens(DateTimeOffset now)
    {
        foreach (var token in _refreshTokens.Where(t => t.IsActive(now)))
            token.Revoke(now);
    }
}