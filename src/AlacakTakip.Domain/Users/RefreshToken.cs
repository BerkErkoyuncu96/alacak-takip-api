using AlacakTakip.Domain.Common;

namespace AlacakTakip.Domain.Users;

/// <summary>
/// Uzun ömürlü oturum yenileme anahtarı. Veritabanında token'ın kendisi değil SHA-256 özeti (hash) tutulur:
/// veritabanı sızsa bile saldırgan bu özetle oturum açamaz.
/// </summary>
public sealed class RefreshToken : Entity
{
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }

    private RefreshToken() { } // EF Core için

    internal static RefreshToken Create(Guid userId, string tokenHash, DateTimeOffset now, DateTimeOffset expiresAt) => new()
    {
        UserId = userId,
        TokenHash = tokenHash,
        CreatedAt = now,
        ExpiresAt = expiresAt
    };

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && ExpiresAt > now;

    public void Revoke(DateTimeOffset now, string? replacedByTokenHash = null)
    {
        if (RevokedAt is not null)
            return;

        RevokedAt = now;
        ReplacedByTokenHash = replacedByTokenHash;
    }
}