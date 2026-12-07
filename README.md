# Alacak & Tahsilat Yönetimi API

[![CI](https://github.com/BerkErkoyuncu96/alacak-takip-api/actions/workflows/ci.yml/badge.svg)](https://github.com/BerkErkoyuncu96/alacak-takip-api/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![SQL Server 2022](https://img.shields.io/badge/SQL%20Server-2022-CC2927)
![Redis](https://img.shields.io/badge/Redis-7-DC382D)
![RabbitMQ](https://img.shields.io/badge/RabbitMQ-4-FF6600)

Bankacılık ve finans süreçlerindeki **alacak takibi ve tahsilat yönetimini** modelleyen bir .NET 10 Web API.
Cari hesaplar, faturalar, tahsilatlar, FIFO mahsup, maker-checker onay akışı, imzalı ödeme sağlayıcısı webhook'ları,
yaşlandırma (aging) raporu ve hesap ekstresi içerir.

Projenin odağı ekranlar değil, **paranın doğru hesaplanması ve hiçbir koşulda iki kez işlenmemesi**:
eşzamanlı istekler, tekrar gönderilen webhook'lar, çöken servisler ve onay süreçleri altında verinin tutarlı kalması.

---

## Öne çıkanlar

| Konu | Ne yapıldı | Nasıl kanıtlandı |
|---|---|---|
| **Ledger tabanlı bakiye** | Bakiye bir kolonda tutulmaz; değiştirilemez (append-only) hareketlerden hesaplanır. Düzeltme = ters kayıt. | Ekstre testi: yürüyen bakiye ve devreden bakiye |
| **İdempotent tahsilat** | `Idempotency-Key` + veritabanı unique index'i (iki katman) | 20 eşzamanlı istek → **1 tahsilat, 1 ledger kaydı, 1 outbox mesajı** |
| **Maker-checker** | Eşik üstü tahsilat onaya düşer; dört göz kuralı domain'de; çifte onaya karşı `rowversion` | Eşzamanlı 2 onay → **1 kayıt**, diğeri 409 |
| **İmzalı webhook** | HMAC-SHA256 imza, 5 dk zaman damgası toleransı (replay koruması), olay bazında tekilleştirme | Aynı olay 10 kez eşzamanlı → **1 Processed, 9 Duplicate** |
| **Transactional outbox** | Olay, tahsilatla **aynı transaction'da** yazılır; arka plan işleyicisi RabbitMQ'ya taşır | Gerçek RabbitMQ container'ında uçtan uca test |
| **İdempotent tüketici** | Bildirim servisi inbox tablosu ile tekrar gelen mesajı işlemez | Aynı mesaj yeniden yayınlandı → bildirim sayısı değişmedi |
| **Performans** | Aging raporu: stored procedure + filtered covering index | Logical read **1.632 → 490 (%70 azalma)** |
| **Cache** | Redis cache-aside, sürüm anahtarıyla invalidation; Redis çökerse sistem yavaşlamadan çalışır | Tahsilat sonrası raporun eski veriyi göstermediği test ediliyor |
| **Test ve CI** | 24 birim + 12 entegrasyon testi; Testcontainers ile gerçek SQL Server, Redis ve RabbitMQ | Her push'ta GitHub Actions |

---

## 3 dakikada çalıştır (Docker)

Gereken tek şey **Docker Desktop**. .NET SDK veya Visual Studio gerekmez.

```bash
git clone https://github.com/BerkErkoyuncu96/alacak-takip-api.git
cd alacak-takip-api
cp .env.example .env          # Windows PowerShell: Copy-Item .env.example .env
docker compose --profile app up -d --build
```

İlk derleme birkaç dakika sürer. Ardından:

| Adres | Ne |
|---|---|
| http://localhost:8088/swagger | API ve etkileşimli dokümantasyon |
| http://localhost:15672 | RabbitMQ yönetim paneli (`.env` içindeki kullanıcı) |

Veritabanı şeması ve demo kullanıcılar açılışta otomatik oluşturulur.

| Kullanıcı | Parola | Rol | Yetki |
|---|---|---|---|
| `maker` | `Maker123!` | Maker | Cari, fatura, tahsilat girer |
| `checker` | `Checker123!` | Checker | Eşik üstü tahsilatları onaylar / reddeder |
| `admin` | `Admin123!` | Admin | Hepsi (ama kendi girdiği kaydı onaylayamaz) |

**Swagger'da denemek için:** `POST /api/auth/login` → yanıttaki `accessToken`'ı kopyala → sağ üstteki **Authorize** düğmesine yapıştır.

Kapatmak için: `docker compose --profile app down` (verileri de silmek için sonuna `-v`).

---

## Mimari

```mermaid
flowchart LR
    client["İstemci / Swagger"] -- "JWT" --> api
    psp["Ödeme sağlayıcısı"] -- "HMAC imzalı webhook" --> api

    subgraph api["AlacakTakip.API"]
        direction TB
        ctrl["Controllers"] --> med["MediatR: Command / Query"]
        med --> dom["Domain: Money, Payment, Ledger, FIFO"]
        outbox["OutboxProcessor (arka plan)"]
    end

    api -- "Yazma: EF Core" --> sql[("SQL Server")]
    api -- "Okuma: Dapper + SP" --> sql
    api <-- "cache-aside" --> redis[("Redis")]
    outbox -- "publish + confirm" --> mq[("RabbitMQ")]
    mq --> worker["NotificationWorker"]
    worker -- "inbox + bildirim" --> sql
```

### Bir tahsilatın yolculuğu

```mermaid
sequenceDiagram
    participant C as İstemci
    participant A as API
    participant DB as SQL Server
    participant O as OutboxProcessor
    participant MQ as RabbitMQ
    participant W as NotificationWorker

    C->>A: POST /api/payments (Idempotency-Key)
    A->>DB: Tek transaction: Payment + mahsup + Ledger + OutboxMessage
    A->>A: Redis'te rapor sürümünü artır (cache invalidation)
    A-->>C: 201 Created
    loop 2 saniyede bir
        O->>DB: Yayınlanmamış mesajlar (UPDLOCK, READPAST)
        O->>MQ: payment.completed (persistent, publisher confirm)
        O->>DB: ProcessedAt = now
    end
    MQ->>W: payment.completed
    W->>DB: Tek transaction: Inbox (MessageId PK) + Notification
    W-->>MQ: ACK
```

### Katmanlar (Clean Architecture)

| Proje | Sorumluluk | Bağımlılık |
|---|---|---|
| `AlacakTakip.Domain` | Varlıklar ve iş kuralları: `Money`, `Invoice`, `Payment`, `LedgerEntry`, `PaymentAllocator` (FIFO) | Hiçbir şeye bağımlı değil |
| `AlacakTakip.Application` | Use case'ler (CQRS + MediatR), validation, arayüzler, DTO'lar | Domain |
| `AlacakTakip.Infrastructure` | EF Core, Dapper + stored procedure, Redis, RabbitMQ, outbox işleyicisi | Application |
| `AlacakTakip.API` | HTTP, JWT, webhook imza doğrulama, hata eşleme, loglama | Application, Infrastructure |
| `AlacakTakip.NotificationWorker` | Ayrı süreç: mesajı tüketir, bildirim oluşturur | **Hiçbir AlacakTakip projesine** bağımlı değil (sadece mesaj sözleşmesi) |

---

## Tasarım kararları

| Karar | Neden | Değerlendirilen alternatif |
|---|---|---|
| Bakiye kolonu yok, **ledger** var | Her kuruşun kaynağı izlenebilir; geçmiş değiştirilemez; denetim kolaylaşır | Bakiye kolonu: hızlı ama eşzamanlı güncellemede kayar, geçmiş kaybolur |
| `decimal` + `Money` value object | Para birimi karışmasını tip sisteminde engeller; kuruşa yuvarlama tek yerde | `double`: kayan nokta hatası |
| İdempotency'de **kaynak doğru = veritabanı** | Uygulama kontrolü yarışta ikisini de geçirebilir; unique index geçirmez | Sadece uygulama kontrolü ya da dağıtık kilit |
| Aynı anahtar, farklı içerik → **422** | Anahtarın yanlışlıkla yeniden kullanılması sessizce yutulmaz | İlk sonucu körü körüne döndürmek |
| Yazma EF Core, raporlar **Dapper + SP** | Yazmada domain modeli ve change tracking; raporda tam SQL kontrolü ve index'e göre yazılmış sorgu | Her şey EF: rapor sorguları kontrolsüz SQL üretir |
| **Transactional outbox** | DB ve broker tek transaction'a alınamaz (dual-write); outbox ile mesaj ya hiç oluşmaz ya da mutlaka gider | `SaveChanges` sonrası doğrudan publish |
| At-least-once + **inbox** | Exactly-once dağıtık sistemde pratikte yok; tekrar gelen mesaj tüketicide ayıklanır | Exactly-once varsaymak |
| Cache invalidation **senkron** ve **sürüm anahtarıyla** | Read-your-writes: tahsilatı giren kullanıcı ekstrede hemen görür; `KEYS` taraması gerekmez | Kuyrukla asenkron invalidation, anahtar silme |
| Redis'e ulaşılamazsa **fail-fast** | Cache hızlandırıcıdır, bağımlılık değil; Redis çökünce istekler 5 sn beklemez | Her istekte bağlantı zaman aşımını beklemek |
| `EnableRetryOnFailure` | Eşzamanlı tahsilatlarda SQL Server deadlock'u (1205) yeniden denenir | Deadlock'ta 500 dönmek (entegrasyon testi yakaladı) |
| Webhook'ta bilinmeyen cari → **200 + Failed kaydı** | 500 dönülürse sağlayıcı sonsuza kadar tekrar dener; olay manuel incelemeye düşer | 4xx/5xx dönmek |
| Worker kendi şemasının sahibi | Servisler bağımsız deploy edilebilir; API migration'ları worker tablolarını bilmez | Tek ortak migration |

---

## Güvenilirlik ve eşzamanlılık

- **İdempotency (iki katman):** Önce anahtar aranır (hızlı yol). Eşzamanlı istekler bu kontrolü birlikte geçerse unique index ikinciyi reddeder, kazanan kayıt döndürülür.
- **Optimistic concurrency:** `Invoice` ve `Payment` üzerinde `rowversion`. Aynı anda iki onay gelirse ikincisi 409 alır.
- **Deadlock:** Aynı faturalara eşzamanlı mahsup kilitleri ters sırada alabilir; EF retry stratejisi kurban transaction'ı yeniden dener.
- **Outbox işleyicisi:** `UPDLOCK, READPAST` ile birden fazla API kopyası aynı mesajı almaz.
- **Bildirim servisi:** Manuel ACK; bildirim veritabanına yazılmadan mesaj onaylanmaz. İşlenemeyen mesaj dead-letter kuyruğuna gider.
- **Bağımlılık çöküşleri:** Redis kapalı → raporlar doğrudan veritabanından. RabbitMQ kapalı → tahsilat yine başarılı, mesaj outbox'ta bekler. Worker kapalı → mesaj kalıcı kuyrukta bekler.

---

## Performans: aging raporu

Aging raporu tüm açık faturaları vade dilimlerine (vadesi gelmemiş, 1–30, 31–60, 61–90, 90+ gün) ayırır ve bankada her sabah açılan tipik bir rapordur.

| | Logical reads |
|---|---|
| İndekssiz (tablo taraması) | 1.632 |
| `IX_Invoices_Aging` (filtered + covering) ile | **490 (%70 azalma)** |

- **Filtered index:** Sadece açık faturaları içerir (`Status <> 'Paid'`). Kapanan faturalar index'ten çıkar; index veri büyüdükçe küçük kalır.
- **Covering:** Raporun ihtiyaç duyduğu kolonlar `INCLUDE` ile index'te; tabloya geri dönüş (key lookup) yok.
- **`OPTION (RECOMPILE)`:** Tek cari ve tüm cariler gibi çok farklı parametrelerde parameter sniffing yerine her çağrıya uygun plan.
- **Hesap ekstresi:** Yürüyen bakiye `SUM() OVER (ORDER BY ...)` window function ile tek sorguda; devreden bakiye ayrı bir sorgu (`QueryMultiple`).

Ölçümü tekrarlamak için: `tools/sql/perf-seed.sql` → `tools/sql/perf-measure.sql` → `tools/sql/perf-cleanup.sql`
(`sqlcmd` ile çalıştırırken `-I` parametresi gerekir; filtered index'li tablolara yazmak `QUOTED_IDENTIFIER ON` ister).

---

## Testler

```bash
dotnet test        # Docker açık olmalı (entegrasyon testleri container açar)
```

| Proje | Sayı | Kapsam |
|---|---|---|
| `AlacakTakip.UnitTests` | 24 | `Money` yuvarlama ve para birimi, FIFO mahsup, onay kuralları, log maskeleme, webhook imzası, outbox mesajı |
| `AlacakTakip.IntegrationTests` | 12 | Gerçek SQL Server + Redis + RabbitMQ (Testcontainers) üzerinde HTTP'den veritabanına uçtan uca |

Entegrasyon testleri sadece HTTP durum koduna bakmaz; **veritabanında gerçekte ne oluştuğunu sayar**:

- 20 eşzamanlı aynı anahtarlı tahsilat → 1 tahsilat, 1 ledger kaydı, 1 outbox mesajı
- Aynı anahtar, farklı tutar → 422
- 10 eşzamanlı aynı webhook → 1 Processed; yanlış imza → 401 ve veritabanına hiçbir şey yazılmaz; eski zaman damgası → 401
- Maker onaylayamaz (403); kayıt sahibi kendi kaydını onaylayamaz (422); eşzamanlı 2 onay → 1 kayıt; reddedilen tahsilat ledger'a girmez
- Aging dilimleri, FIFO mahsup ve tahsilattan sonra cache'in eski raporu göstermemesi
- Ekstrede yürüyen bakiye, devreden bakiye ve cari bazında cache invalidation
- Tahsilat olayının RabbitMQ'ya outbox Id'si ile, kalıcı olarak ulaşması

> Bu testler geliştirme sırasında gerçek bir hata yakaladı: eşzamanlı tahsilatlarda SQL Server deadlock'u 500 dönüyordu.
> Çözüm, EF Core retry stratejisi ve retry stratejisiyle uyumlu hale getirilen outbox transaction'ı oldu.

---

## Güvenlik

- **JWT** (15 dk) + **dönen refresh token** (veritabanında SHA-256 hash'i saklanır; çalınmış token yeniden kullanılırsa kullanıcının tüm oturumları iptal edilir)
- Parolalar **PBKDF2-SHA512, 210.000 iterasyon**
- **Fallback authorization policy:** Açıkça izin verilmeyen her endpoint giriş ister
- Rol tabanlı yetki (Maker / Checker / Admin) + domain'de **dört göz kuralı**
- Webhook'ta **HMAC-SHA256** imza, sabit zamanlı karşılaştırma, replay koruması
- **Log maskeleme:** IBAN, vergi numarası ve parolalar loglara açık yazılmaz (`TR33******************1326`)
- Gizli bilgiler koda girmez: geliştirmede user-secrets, Docker'da `.env` (git'e girmez)
- CI'da `NU1903` hata kabul edilir: yüksek riskli güvenlik açığı olan bir paketle build geçmez
- Container'lar root olmayan kullanıcıyla çalışır

---

## API uç noktaları

| Yöntem | Yol | Rol |
|---|---|---|
| POST | `/api/auth/login`, `/api/auth/refresh` | Herkes |
| POST / GET | `/api/customers`, `/api/customers/{id}` | Yazma: Maker, Admin · Okuma: giriş yapmış |
| GET | `/api/customers/{id}/statement?from=&to=&currency=` | Giriş yapmış |
| POST / GET | `/api/invoices`, `/api/invoices/{id}` | Yazma: Maker, Admin · Okuma: giriş yapmış |
| POST | `/api/payments` (`Idempotency-Key` zorunlu) | Maker, Admin |
| GET | `/api/payments/{id}`, `/api/payments/pending` | Giriş yapmış |
| POST | `/api/payments/{id}/approve`, `/api/payments/{id}/reject` | Checker, Admin |
| POST | `/api/webhooks/payments` | Ödeme sağlayıcısı (HMAC imzası) |
| GET | `/api/reports/aging?asOfDate=&customerId=&currency=` | Giriş yapmış |

Hatalar standart **ProblemDetails** (RFC 9457) olarak döner: 400 validation, 401, 403, 404, 409 (çakışma / eşzamanlılık), 422 (iş kuralı / idempotency anahtarı yeniden kullanımı).
Tüm istekler `src/AlacakTakip.API/AlacakTakip.API.http` dosyasında örneklerle hazır.

---

## Geliştirme ortamı (Visual Studio)

```bash
# 1) Sadece altyapı: SQL Server, Redis, RabbitMQ
docker compose up -d

# 2) Gizli bilgiler (API)
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost,1433;Database=AlacakTakip;User Id=sa;Password=<MSSQL_SA_PASSWORD>;TrustServerCertificate=True" --project src/AlacakTakip.API
dotnet user-secrets set "ConnectionStrings:RabbitMq" "amqp://<RABBITMQ_USER>:<RABBITMQ_PASSWORD>@localhost:5672/" --project src/AlacakTakip.API
dotnet user-secrets set "Jwt:SigningKey" "<en az 32 karakter>" --project src/AlacakTakip.API
dotnet user-secrets set "Webhooks:PaymentProvider:Secret" "<gizli anahtar>" --project src/AlacakTakip.API

# 3) Gizli bilgiler (bildirim servisi)
dotnet user-secrets set "ConnectionStrings:Default" "<API ile aynı>" --project src/AlacakTakip.NotificationWorker
dotnet user-secrets set "ConnectionStrings:RabbitMq" "<API ile aynı>" --project src/AlacakTakip.NotificationWorker

# 4) Veritabanı
dotnet ef database update --project src/AlacakTakip.Infrastructure --startup-project src/AlacakTakip.API
```

Visual Studio'da **Configure Startup Projects → Multiple** ile `AlacakTakip.API` ve `AlacakTakip.NotificationWorker` birlikte başlatılır.
Swagger: https://localhost:7180/swagger

Yardımcı script'ler (`tools/`):

| Script | Ne yapar |
|---|---|
| `Send-TestWebhooks.ps1` | İmzalı webhook senaryoları: geçerli, tekrar, değiştirilmiş gövde, yanlış anahtar, replay, 10 eşzamanlı teslim |
| `Test-OutboxScenarios.ps1` | Worker kapalıyken mesajın kuyrukta beklemesi ve webhook → bildirim zinciri |
| `sql/perf-*.sql` | Aging raporu performans ölçümü |

---

## Proje yapısı

```
├── src
│   ├── AlacakTakip.Domain                 # Varlıklar, Money, Ledger, FIFO mahsup, iş kuralları
│   ├── AlacakTakip.Application            # Command/Query handler'ları, validation, pipeline behavior'ları
│   ├── AlacakTakip.Infrastructure         # EF Core, migration'lar, Dapper raporları, Redis, RabbitMQ, outbox
│   ├── AlacakTakip.API                    # Controller'lar, JWT, webhook doğrulama, Serilog, OpenAPI
│   └── AlacakTakip.NotificationWorker     # Ayrı servis: RabbitMQ tüketicisi, inbox, bildirim
├── tests
│   ├── AlacakTakip.UnitTests
│   └── AlacakTakip.IntegrationTests       # WebApplicationFactory + Testcontainers
├── tools                                  # Test script'leri ve performans SQL'leri
├── .github/workflows/ci.yml               # Build + test + Docker imajları
└── docker-compose.yml                     # Altyapı; --profile app ile tüm sistem
```

---

## Teknolojiler

.NET 10 · ASP.NET Core · EF Core 10 · Dapper · SQL Server 2022 · MediatR · FluentValidation · Redis (StackExchange.Redis) ·
RabbitMQ (RabbitMQ.Client 7) · Serilog · xUnit · Testcontainers · Docker · GitHub Actions

---

## Bilinçli olarak kapsam dışı bırakılanlar

Gerçek bir sistemde bir sonraki adımlar şunlar olurdu; bu projede bilinçli olarak eklenmedi:

- **Cache stampede koruması:** TTL dolduğu anda aynı rapor için çok sayıda istek veritabanına gider. Yoğun senaryoda `HybridCache` veya Redis üzerinde kısa kilit.
- **Gecikmeli yeniden deneme kuyruğu:** İşlenemeyen mesaj şu an doğrudan dead-letter kuyruğuna gider; bir sonraki adım TTL'li retry kuyruğu.
- **Outbox temizliği:** Yayınlanmış kayıtlar birikir (filtered index sayesinde performansı etkilemez); canlıda periyodik temizlik job'ı.
- **CD:** İmajların registry'ye gönderilmesi ve deploy. Migration'lar canlıda uygulama açılışında değil, deploy hattında ayrı adım olarak uygulanmalı.
- **Audit log** ve **DBS (Doğrudan Borçlandırma Sistemi)** entegrasyonu.

---

Berk Erkoyuncu · [GitHub](https://github.com/BerkErkoyuncu96)
