namespace AlacakTakip.API.Contracts;

/// <summary>Tahsilat isteğinin gövdesi. Idempotency anahtarı gövdede değil, Idempotency-Key header'ında gelir.</summary>
public sealed record CreatePaymentRequest(Guid CustomerId, decimal Amount, string Currency);
