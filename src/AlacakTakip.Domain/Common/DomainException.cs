namespace AlacakTakip.Domain.Common;

/// <summary>
/// Bir iş kuralı ihlal edildiğinde fırlatılır. API katmanında 400/422 olarak döneceğiz (Faz 3).
/// </summary>
public sealed class DomainException(string message) : Exception(message);
