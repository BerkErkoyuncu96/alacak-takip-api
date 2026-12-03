using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Exceptions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Auth;

public sealed record RefreshTokenCommand(string RefreshToken) : IRequest<AuthResponse>;

public sealed class RefreshTokenValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenValidator() => RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(200);
}

/// <summary>
/// Refresh token rotation: her yenilemede eski token iptal edilir, yenisi verilir.
/// İptal edilmiş bir token tekrar gelirse token çalınmış kabul edilir ve kullanıcının tüm oturumları kapatılır.
/// </summary>
public sealed class RefreshTokenHandler(
    IApplicationDbContext db,
    ITokenService tokens,
    TimeProvider time) : IRequestHandler<RefreshTokenCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        var hash = tokens.HashToken(request.RefreshToken);
        var user = await db.Users
            .Include(u => u.RefreshTokens)
            .FirstOrDefaultAsync(u => u.RefreshTokens.Any(t => t.TokenHash == hash), cancellationToken)
            ?? throw new UnauthorizedException("Geçersiz refresh token.");

        var current = user.RefreshTokens.Single(t => t.TokenHash == hash);
        var now = time.GetUtcNow();

        if (current.RevokedAt is not null)
        {
            user.RevokeAllRefreshTokens(now);
            await db.SaveChangesAsync(cancellationToken); // iptali kaydet, sonra reddet
            throw new UnauthorizedException("Bu refresh token daha önce kullanılmış. Güvenlik için tüm oturumlar kapatıldı.");
        }

        if (!current.IsActive(now))
            throw new UnauthorizedException("Refresh token süresi dolmuş. Lütfen tekrar giriş yapın.");

        var response = AuthTokenIssuer.Issue(user, tokens, now);
        current.Revoke(now, replacedByTokenHash: tokens.HashToken(response.RefreshToken));

        await db.SaveChangesAsync(cancellationToken);
        return response;
    }
}