using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Exceptions;

namespace AlacakTakip.API.Authentication;

/// <summary>Kullanıcı Id'sini doğrulanmış JWT'nin "sub" alanından okur.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid UserId
    {
        get
        {
            var value = accessor.HttpContext?.User.FindFirst(JwtClaimNames.Subject)?.Value;
            return Guid.TryParse(value, out var id)
                ? id
                : throw new UnauthorizedException("Oturum bilgisi okunamadı. Lütfen tekrar giriş yapın.");
        }
    }
}