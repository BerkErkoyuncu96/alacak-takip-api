using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Exceptions;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Auth;

public sealed record LoginCommand(string Username, string Password) : IRequest<AuthResponse>;

public sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(x => x.Username).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(200);
    }
}

public sealed class LoginHandler(
    IApplicationDbContext db,
    IPasswordHasher hasher,
    ITokenService tokens,
    TimeProvider time) : IRequestHandler<LoginCommand, AuthResponse>
{
    private const string InvalidCredentials = "Kullanıcı adı veya parola hatalı.";

    public async Task<AuthResponse> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var username = request.Username.Trim().ToLowerInvariant();
        var user = await db.Users
            .Include(u => u.RefreshTokens)
            .FirstOrDefaultAsync(u => u.Username == username, cancellationToken);

        if (user is null)
        {
            // Kullanıcı yokken de parola özeti hesaplanır: yanıt süresinden "bu kullanıcı var mı" anlaşılamasın.
            hasher.Hash(request.Password);
            throw new UnauthorizedException(InvalidCredentials);
        }

        if (!hasher.Verify(request.Password, user.PasswordHash))
            throw new UnauthorizedException(InvalidCredentials);

        var response = AuthTokenIssuer.Issue(user, tokens, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return response;
    }
}