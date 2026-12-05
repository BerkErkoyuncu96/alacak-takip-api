using System.Globalization;

namespace AlacakTakip.NotificationWorker;

/// <summary>
/// API'nin yayınladığı "payment.completed" mesajının tüketici tarafındaki karşılığı.
/// API'nin sınıfı paylaşılmaz: tüketici sadece ihtiyaç duyduğu alanları tanımlar (tolerant reader).
/// API yeni bir alan eklerse bu servis kırılmaz.
/// </summary>
internal sealed record PaymentCompletedMessage(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid PaymentId,
    Guid CustomerId,
    decimal Amount,
    string Currency,
    string Channel);

internal sealed record Notification(
    Guid Id,
    Guid CustomerId,
    string Channel,
    string Subject,
    string Body,
    DateTimeOffset CreatedAt)
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    public static Notification ForPaymentCompleted(PaymentCompletedMessage message, DateTimeOffset now) => new(
        Id: Guid.CreateVersion7(),
        CustomerId: message.CustomerId,
        Channel: "Email",
        Subject: "Tahsilatınız alındı",
        Body: string.Create(Turkish,
            $"{message.Amount:N2} {message.Currency} tutarındaki ödemeniz {message.OccurredAt:dd.MM.yyyy HH:mm} (UTC) itibarıyla hesabınıza işlenmiştir. Referans: {message.PaymentId}"),
        CreatedAt: now);
}