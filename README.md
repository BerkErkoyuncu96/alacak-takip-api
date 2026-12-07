# Alacak & Tahsilat Yönetimi API

[![CI](https://github.com/BerkErkoyuncu96/alacak-takip-api/actions/workflows/ci.yml/badge.svg)](https://github.com/BerkErkoyuncu96/alacak-takip-api/actions/workflows/ci.yml)

Bankacılık ve finans süreçlerindeki **alacak takibi ve tahsilat yönetimini** modelleyen bir .NET 10 Web API.
Cari hesaplar, faturalar, tahsilatlar, mahsup, onay akışı (maker-checker), ödeme sağlayıcısı webhook'ları ve
yaşlandırma (aging) raporu içerir.

![.NET](https://img.shields.io/badge/.NET-10_LTS-512BD4)
![C#](https://img.shields.io/badge/C%23-latest-239120)
![SQL Server](https://img.shields.io/badge/SQL_Server-2022-CC2927)
![EF Core](https://img.shields.io/badge/EF_Core-10-512BD4)
![Dapper](https://img.shields.io/badge/Dapper-2.1-blue)
![Docker](https://img.shields.io/badge/Docker-Compose-2496ED)
![Tests](https://img.shields.io/badge/unit_tests-22_passing-brightgreen)

> **Neden bu proje?** Daha önce bir ERP sisteminde cari hesap ve alacak modülü geliştirdim. Bu proje, o alan
> bilgisini bankacılık standartlarında (denetlenebilirlik, dört göz prensibi, idempotency, eşzamanlılık güvenliği,
> hassas veri koruması) yeniden ele aldığım bir çalışma.

---

## Öne çıkanlar

| Konu | Ne yapıldı | Nerede |
|---|---|---|
| **Ledger (çift taraflı kayıt)** | Bakiye bir kolonda tutulmaz; değiştirilemez hareketlerden hesaplanır. Düzeltme ters kayıtla yapılır. | [`LedgerEntry.cs`](src/AlacakTakip.Domain/Ledger/LedgerEntry.cs) |
| **FIFO mahsup** | Tahsilat, carinin açık faturalarına vadesi en eskiden başlayarak dağıtılır; artan tutar avans olarak kalır. | [`PaymentAllocator.cs`](src/AlacakTakip.Domain/Services/PaymentAllocator.cs) |
| **Maker-checker** | Eşik üstü manuel tahsilat ikinci bir kullanıcı onaylamadan kesinleşmez. Kimse kendi işlemini onaylayamaz (Admin dahil). Kural domain'de. | [`Payment.cs`](src/AlacakTakip.Domain/Payments/Payment.cs) |
| **İki katmanlı idempotency** | `Idempotency-Key` önce uygulamada kontrol edilir; eşzamanlı istekler için veritabanı unique index'i son savunma hattıdır. Aynı anahtar farklı içerikle gelirse `422`. | [`CreatePayment.cs`](src/AlacakTakip.Application/Payments/Commands/CreatePayment.cs) |
| **İmzalı webhook** | HMAC-SHA256 imza, zaman damgalı replay koruması, `eventId` ile idempotency, ham gövdenin denetim için saklanması. | [`WebhooksController.cs`](src/AlacakTakip.API/Controllers/WebhooksController.cs), [`WebhookSignatureVerifier.cs`](src/AlacakTakip.API/Webhooks/WebhookSignatureVerifier.cs) |
| **Aging raporu** | Stored procedure + Dapper, filtrelenmiş kapsayan index, `OPTION (RECOMPILE)`. Performansı ölçüldü (aşağıda). | [`AddAgingReport` migration](src/AlacakTakip.Infrastructure/Persistence/Migrations) |
| **Hesap ekstresi** | Devreden bakiye + `SUM() OVER (... ROWS ...)` ile yürüyen bakiye, tek veritabanı gidiş-dönüşü (`QueryMultiple`). | [`DapperReportQueries.cs`](src/AlacakTakip.Infrastructure/Reports/DapperReportQueries.cs) |
| **Kimlik doğrulama** | JWT (15 dk) + dönen refresh token (7 gün). Tekrar kullanılan refresh token çalınmış sayılır ve kullanıcının tüm oturumları kapatılır. | [`RefreshAccessToken.cs`](src/AlacakTakip.Application/Auth/RefreshAccessToken.cs) |
| **Güvenli varsayılan** | Fallback authorization policy: `[AllowAnonymous]` yazılmayan her endpoint giriş ister. | [`Program.cs`](src/AlacakTakip.API/Program.cs) |
| **KVKK uyumlu loglama** | Serilog ile yapılandırılmış log; IBAN, vergi numarası, parola ve token'lar merkezi bir enricher'da maskelenir. Her logda `TraceId`. | [`SensitiveDataMaskingEnricher.cs`](src/AlacakTakip.API/Logging/SensitiveDataMaskingEnricher.cs) |

---

## Mimari

Clean Architecture + CQRS. Bağımlılıklar içe doğrudur; Domain hiçbir projeye bağlı değildir.

```mermaid
flowchart TB
    API["<b>API</b><br/>Controller, JWT, ProblemDetails,<br/>Serilog, webhook imza doğrulama"]
    APP["<b>Application</b><br/>Command / Query + Handler (MediatR),<br/>FluentValidation, logging pipeline"]
    INF["<b>Infrastructure</b><br/>EF Core (yazma), Dapper + SP (okuma),<br/>PBKDF2 parola özeti"]
    DOM["<b>Domain</b><br/>Entity, Money, iş kuralları,<br/>mahsup, maker-checker"]
    DB[("SQL Server")]

    API --> APP
    API --> INF
    INF --> APP
    APP --> DOM
    INF --> DB
```

**Yazma tarafı:** EF Core, iş kuralları domain nesnelerinde.
**Okuma tarafı (raporlar):** Dapper + stored procedure / parametreli SQL; EF'in değişiklik takibine gerek yok.

---

## Teknolojiler

.NET 10 (LTS) · ASP.NET Core Web API · EF Core 10 · Dapper · SQL Server 2022 · MediatR 12 · FluentValidation ·
JWT Bearer · Serilog · xUnit · Docker Compose

---

## Hızlı başlangıç

**Gerekenler:** .NET 10 SDK, Docker Desktop

```bash
# 1) Veritabanı
cp .env.example .env               # Windows PowerShell: Copy-Item .env.example .env
docker compose up -d

# 2) Gizli ayarlar (repoya girmez)
dotnet user-secrets set ConnectionStrings:Default 'Server=localhost,1433;Database=AlacakTakip;User Id=sa;Password=Alacak_Dev_2026!;TrustServerCertificate=True' --project src/AlacakTakip.API
dotnet user-secrets set Jwt:SigningKey '<en az 32 byte rastgele değer>' --project src/AlacakTakip.API
dotnet user-secrets set Webhooks:PaymentProvider:Secret '<en az 32 byte rastgele değer>' --project src/AlacakTakip.API

# 3) Şema + stored procedure
dotnet tool install --global dotnet-ef --version 10.0.0
dotnet ef database update --project src/AlacakTakip.Infrastructure --startup-project src/AlacakTakip.API

# 4) Çalıştır
dotnet run --project src/AlacakTakip.API --launch-profile https
```

- Swagger UI: `https://localhost:7180/swagger`
- Uçtan uca senaryo (giriş → cari → fatura → tahsilat → onay → rapor): [`AlacakTakip.API.http`](src/AlacakTakip.API/AlacakTakip.API.http)
- Webhook senaryoları: `powershell -ExecutionPolicy Bypass -File tools/Send-TestWebhooks.ps1`

**Geliştirme kullanıcıları** (sadece Development ortamında otomatik oluşturulur):

| Kullanıcı | Parola | Rol | Yetki |
|---|---|---|---|
| `admin` | `Admin123!` | Admin | Her şey (kendi işlemini onaylayamaz) |
| `maker` | `Maker123!` | Maker | Cari, fatura, tahsilat oluşturma |
| `checker` | `Checker123!` | Checker | Onay bekleyen tahsilatları onaylama / reddetme |

---

## API

| Metot | Endpoint | Açıklama | Rol |
|---|---|---|---|
| POST | `/api/auth/login` | Giriş; access + refresh token | Herkes |
| POST | `/api/auth/refresh` | Token yenileme (rotation) | Herkes |
| GET / POST | `/api/customers` | Cari listesi / oluşturma | Okuma: tümü · Yazma: Admin, Maker |
| GET | `/api/customers/{id}` | Cari detayı + para birimi bazında bakiye | Tümü |
| GET | `/api/customers/{id}/statement` | Hesap ekstresi (`from`, `to`, `currency`) | Tümü |
| GET / POST | `/api/invoices` | Fatura listesi / oluşturma | Okuma: tümü · Yazma: Admin, Maker |
| POST | `/api/payments` | Manuel tahsilat (`Idempotency-Key` header'ı zorunlu) | Admin, Maker |
| GET | `/api/payments/pending` | Onay kuyruğu | Admin, Checker |
| POST | `/api/payments/{id}/approve` | Onay | Admin, Checker |
| POST | `/api/payments/{id}/reject` | Red (gerekçe zorunlu) | Admin, Checker |
| POST | `/api/webhooks/payments` | Ödeme sağlayıcısı bildirimi (HMAC imzalı) | İmza ile |
| GET | `/api/reports/aging` | Yaşlandırma raporu (`asOfDate`, `customerId`, `currency`) | Tümü |

Bütün hatalar [RFC 7807 ProblemDetails](https://www.rfc-editor.org/rfc/rfc7807) formatında ve `traceId` ile döner:
`400` doğrulama · `401` kimlik · `403` yetki · `404` bulunamadı · `409` çakışma · `422` iş kuralı.

---

## Tasarım kararları

**Bakiye neden bir kolonda değil?**
Kolondaki bakiye her güncellemede eski değerini kaybeder. Ledger'da her hareket değiştirilemez bir kayıt olduğu
için geçmişteki herhangi bir anın bakiyesi yeniden hesaplanabilir ve her kuruşun kaynağı bellidir. Hesap ekstresi
bu kararın doğrudan sonucu.

**Idempotency neden iki katmanlı?**
"Anahtar kullanılmış mı?" kontrolü ile kaydın yazılması arasında küçük bir zaman aralığı var (check-then-act race).
Aynı anda gelen iki istek bu aralıkta kontrolü birlikte geçebilir. Unique index ikinci kaydı fiziksel olarak
engeller; yakalanan hata sonrası kazanan kayıt istemciye döndürülür. **Doğruluğun son kaynağı veritabanıdır.**
Aynı anahtarla 20 eşzamanlı istek gönderildiğinde: 1 × `201`, 19 × `200`, veritabanında tek kayıt.

**Maker-checker neden domain'de?**
Kural controller'da olsaydı başka bir kod yolu (batch job, yeni bir endpoint) onu atlayabilirdi. `Payment.Approve`
metodu hangi yoldan çağrılırsa çağrılsın aynı kontrolü yapar. Aynı tahsilatı iki kişi aynı anda onaylarsa
`RowVersion` (optimistic concurrency) ikinci onayı `409` ile reddeder; mahsup iki kez yapılmaz.

**Webhook tahsilatı neden onaya düşmüyor? Bilinmeyen cari için neden `200`?**
Maker-checker insan hatasına karşı bir kontrol; webhook'ta ödemeyi banka/POS teyit etmiş ve bildirimin gerçekliği
imzayla kanıtlanmış durumda. Kalıcı hatalarda (bilinmeyen cari) `5xx` dönülürse sağlayıcı sonsuza kadar yeniden
dener; olay `Failed` olarak gerekçesiyle saklanır ve manuel incelemeye düşer.

**Neden hem EF Core hem Dapper?**
Yazma tarafında iş kuralları domain nesnelerinde ve EF'in değişiklik takibi işe yarıyor. Raporlarda ise entity'ye
ve değişiklik takibine ihtiyaç yok; Dapper sonucu doğrudan DTO'ya eşler. Aging raporu **stored procedure**
(plan yönetimi ve `RECOMPILE` gerekiyordu), hesap ekstresi **parametreli SQL** (tek cari, basit sorgu).
SP'ler EF migration'ı içinde versiyonlanır ve `database update` ile her ortama aynı şekilde kurulur.

**Neden `Guid.CreateVersion7()`?**
Rastgele GUID'ler (v4) clustered index'in ortasına eklenir ve sayfa bölünmesine (fragmentation) yol açar. v7 GUID'ler
zamana göre sıralı olduğu için kayıtlar index'in sonuna eklenir. Performans testinde rastgele `NEWID()` ile üretilen
veride bu etki ölçümlere de yansıdı.

**Neden .NET 10 ve MediatR 12?**
.NET 10 LTS (Kasım 2028'e kadar destekli); .NET 8 ve 9'un desteği Kasım 2026'da sona erdi. MediatR 13 ve sonrası
ticari lisanslı olduğu için MIT lisanslı 12.x serisi kullanıldı.

---

## Performans: aging raporu

100.000 sentetik fatura (yaklaşık 40.000 açık), `SET STATISTICS IO` ile ölçüldü.
Ölçüm script'leri: [`tools/sql/`](tools/sql)

| | `Invoices` logical reads |
|---|---|
| Filtrelenmiş kapsayan index **yok** | 1.632 |
| Filtrelenmiş kapsayan index **var** | **490** (%70 azalma) |

Index sadece ödenmemiş faturaları (`WHERE Status <> 'Paid'`) ve raporun ihtiyaç duyduğu kolonları (`INCLUDE`)
taşıdığı için SQL Server asıl tabloya gitmeden raporu bu index'ten üretir. Veri tamamen bellekteyken süre farkı
küçüktür (~90 ms / ~105 ms); asıl kazanç okunan sayfa sayısında, yani veri belleğe sığmadığında ve eşzamanlı yük
altında.

---

## Testler

```bash
dotnet test
```

- **22 unit test:** `Money`, FIFO mahsup ve sıralama, dört göz kuralı, log maskeleme, webhook imza doğrulama
  (geçerli imza, değiştirilmiş gövde, yanlış anahtar, replay, eksik header).
- **Eşzamanlılık:** Aynı `Idempotency-Key` ile 20 eşzamanlı istek ve aynı webhook olayı ile 10 eşzamanlı istek;
  her ikisinde de tek kayıt oluşur.

---

## Proje yapısı

```
src/
  AlacakTakip.Domain/           Entity, Money, ledger, mahsup, maker-checker kuralları
  AlacakTakip.Application/      Command/Query + Handler, validation, logging pipeline, rapor DTO'ları
  AlacakTakip.Infrastructure/   EF Core, migration'lar (SP dahil), Dapper sorguları, parola özeti
  AlacakTakip.API/              Controller, JWT, webhook imza doğrulama, hata yönetimi, Serilog
tests/
  AlacakTakip.UnitTests/
  AlacakTakip.IntegrationTests/ (yol haritasında)
tools/
  Send-TestWebhooks.ps1         İmzalı webhook senaryoları
  sql/                          Performans ölçüm script'leri
```

---

## Yol haritası

- [ ] Redis ile aging raporu ve ekstre önbelleği; tahsilat geldiğinde invalidation
- [ ] Transactional outbox + RabbitMQ ile tahsilat bildirimleri
- [ ] Testcontainers ile gerçek SQL Server üzerinde integration testler
- [ ] API'nin de docker-compose'a alınması, GitHub Actions CI
- [ ] DBS (Doğrudan Borçlandırma Sistemi) simülasyonu ve gün sonu batch işlemleri
