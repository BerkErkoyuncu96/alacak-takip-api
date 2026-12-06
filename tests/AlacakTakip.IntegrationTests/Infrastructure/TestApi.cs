using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AlacakTakip.IntegrationTests.Infrastructure;

/// <summary>DevelopmentDataSeeder'ın oluşturduğu kullanıcılar.</summary>
public static class TestUsers
{
    public static readonly (string Username, string Password) Maker = ("maker", "Maker123!");
    public static readonly (string Username, string Password) Checker = ("checker", "Checker123!");
    public static readonly (string Username, string Password) Admin = ("admin", "Admin123!");
}

/// <summary>Testlerde tekrar eden API çağrıları. Beklenmeyen durum kodunda yanıt gövdesiyle birlikte hata verir.</summary>
public static class TestApi
{
    /// <summary>Onay eşiğinin (50.000 TL) üstünde: maker-checker akışına düşer.</summary>
    public const decimal AmountRequiringApproval = 60_000m;

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    public static Task<HttpClient> CreateMakerClientAsync(this ApiFactory factory) =>
        factory.CreateClientAsAsync(TestUsers.Maker);

    public static Task<HttpClient> CreateCheckerClientAsync(this ApiFactory factory) =>
        factory.CreateClientAsAsync(TestUsers.Checker);

    public static Task<HttpClient> CreateAdminClientAsync(this ApiFactory factory) =>
        factory.CreateClientAsAsync(TestUsers.Admin);

    public static async Task<HttpClient> CreateClientAsAsync(this ApiFactory factory, (string Username, string Password) user)
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { username = user.Username, password = user.Password });
        await EnsureStatusAsync(response, HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
        return client;
    }

    public static async Task<Guid> CreateCustomerAsync(this HttpClient client)
    {
        var taxNumber = Random.Shared.NextInt64(1_000_000_000, 9_999_999_999).ToString();
        var response = await client.PostAsJsonAsync("/api/customers", new
        {
            title = $"Test Cari {taxNumber}",
            taxNumber,
            iban = "TR330006100519786457841326"
        });
        await EnsureStatusAsync(response, HttpStatusCode.Created);
        return await ReadIdAsync(response);
    }

    public static async Task<Guid> CreateInvoiceAsync(
        this HttpClient client, Guid customerId, string number, decimal amount, DateOnly dueDate)
    {
        var response = await client.PostAsJsonAsync("/api/invoices", new
        {
            customerId,
            number,
            amount,
            currency = "TRY",
            issueDate = dueDate.AddDays(-30),
            dueDate
        });
        await EnsureStatusAsync(response, HttpStatusCode.Created);
        return await ReadIdAsync(response);
    }

    public static Task<HttpResponseMessage> PostPaymentAsync(
        this HttpClient client, Guid customerId, decimal amount, string? idempotencyKey = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/payments")
        {
            Content = JsonContent.Create(new { customerId, amount, currency = "TRY" })
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey ?? $"it-{Guid.NewGuid():N}");
        return client.SendAsync(request);
    }

    /// <summary>Onay bekleyen bir tahsilat oluşturur (202) ve Id'sini döner.</summary>
    public static async Task<Guid> CreatePendingPaymentAsync(this HttpClient client, Guid customerId)
    {
        var response = await client.PostPaymentAsync(customerId, AmountRequiringApproval);
        await EnsureStatusAsync(response, HttpStatusCode.Accepted);

        var body = await ReadJsonAsync(response);
        Assert.Equal("PendingApproval", body.GetProperty("status").GetString());
        return body.GetProperty("id").GetGuid();
    }

    public static Task<HttpResponseMessage> ApprovePaymentAsync(this HttpClient client, Guid paymentId) =>
        client.PostAsync($"/api/payments/{paymentId}/approve", content: null);

    public static Task<HttpResponseMessage> RejectPaymentAsync(this HttpClient client, Guid paymentId, string reason) =>
        client.PostAsJsonAsync($"/api/payments/{paymentId}/reject", new { reason });

    public static async Task<JsonElement> GetStatementAsync(this HttpClient client, Guid customerId, DateOnly from, DateOnly to)
    {
        var response = await client.GetAsync(
            $"/api/customers/{customerId}/statement?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&currency=TRY");
        await EnsureStatusAsync(response, HttpStatusCode.OK);
        return await ReadJsonAsync(response);
    }

    /// <summary>Ödeme sağlayıcısını taklit eder: gövdeyi HMAC-SHA256 ile imzalar.</summary>
    public static Task<HttpResponseMessage> PostWebhookAsync(
        this HttpClient client, string body, string secret = ApiFactory.WebhookSecret, long? timestamp = null)
    {
        var ts = timestamp ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var signature = "sha256=" + Convert.ToHexStringLower(hmac.ComputeHash(Encoding.UTF8.GetBytes($"{ts}.{body}")));

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/payments")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        request.Headers.Add("X-Signature", signature);
        request.Headers.Add("X-Timestamp", ts.ToString());
        return client.SendAsync(request);
    }

    public static string NewWebhookEvent(Guid customerId, decimal amount, out string eventId)
    {
        eventId = "evt_" + Guid.NewGuid().ToString("N")[..20];
        return JsonSerializer.Serialize(new
        {
            eventId,
            type = "payment.succeeded",
            occurredAt = DateTimeOffset.UtcNow,
            data = new { customerId, amount, currency = "TRY", reference = "IT" }
        });
    }

    public static async Task<Guid> ReadIdAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetGuid();
    }

    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    public static async Task EnsureStatusAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        if (response.StatusCode != expected)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new Xunit.Sdk.XunitException(
                $"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri} → beklenen {(int)expected}, gelen {(int)response.StatusCode}: {body}");
        }
    }
}