namespace AlacakTakip.API.Contracts;

/// <summary>Ödeme sağlayıcısının gönderdiği gövde.</summary>
public sealed record PaymentWebhookPayload(string? EventId, string? Type, DateTimeOffset OccurredAt, PaymentWebhookData? Data);

public sealed record PaymentWebhookData(Guid CustomerId, decimal Amount, string? Currency, string? Reference);