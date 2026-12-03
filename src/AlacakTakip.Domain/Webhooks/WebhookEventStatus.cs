namespace AlacakTakip.Domain.Webhooks;

public enum WebhookEventStatus
{
    Received,   // kaydedildi, henüz karar verilmedi
    Processed,  // tahsilat oluşturuldu
    Ignored,    // desteklenmeyen olay türü
    Failed      // işlenemedi (ör. cari bulunamadı), manuel inceleme gerekli
}