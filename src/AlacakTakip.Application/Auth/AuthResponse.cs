using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Domain.Users;

namespace AlacakTakip.Application.Auth;

public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    string Role);

/// <summary>Giriş ve yenilemede ortak: access token + yeni refresh token üretir.</summary>
internal static class AuthTokenIssuer
{
    public static AuthResponse Issue(User user, ITokenService tokens, DateTimeOffset now)
    {
        var access = tokens.CreateAccessToken(user);
        var rawRefreshToken = tokens.GenerateRefreshToken();
        var refresh = user.IssueRefreshToken(tokens.HashToken(rawRefreshToken), now, tokens.RefreshTokenLifetime);

        return new AuthResponse(access.Token, access.ExpiresAt, rawRefreshToken, refresh.ExpiresAt, user.Role.ToString());
    }
}