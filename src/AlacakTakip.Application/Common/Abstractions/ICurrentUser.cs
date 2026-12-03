namespace AlacakTakip.Application.Common.Abstractions;

/// <summary>İsteği yapan kullanıcı. API katmanı token'dan okuyup sağlar.</summary>
public interface ICurrentUser
{
    Guid UserId { get; }
}