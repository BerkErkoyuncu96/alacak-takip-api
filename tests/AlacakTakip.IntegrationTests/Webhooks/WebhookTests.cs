using System.Net;
using AlacakTakip.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.IntegrationTests.Webhooks;

[Collection(ApiCollection.Name)]
public sealed class WebhookTests(ApiFactory factory)
{
    [Fact]
    public async Task Same_event_delivered_10_times_concurrently_is_processed_once()
    {
        var maker = await factory.CreateMakerClientAsync();
        var customerId = await maker.CreateCustomerAsync();
        var body = TestApi.NewWebhookEvent(customerId, 75m, out var eventId);

        var provider = factory.CreateClient(); // sağlayıcı JWT kullanmaz, imza kullanır
        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => provider.PostWebhookAsync(body)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var statuses = await Task.WhenAll(responses.Select(async r =>
            (await TestApi.ReadJsonAsync(r)).GetProperty("status").GetString()));

        Assert.Equal(1, statuses.Count(s => s == "Processed"));
        Assert.Equal(9, statuses.Count(s => s == "Duplicate"));

        var idempotencyKey = $"webhook:{ApiFactory.WebhookProvider}:{eventId}";
        var paymentCount = await factory.QueryDbAsync(db => db.Payments.CountAsync(p => p.IdempotencyKey == idempotencyKey));
        var eventCount = await factory.QueryDbAsync(db => db.WebhookEvents.CountAsync(e => e.EventId == eventId));

        Assert.Equal(1, paymentCount);
        Assert.Equal(1, eventCount);
    }

    [Fact]
    public async Task Event_signed_with_wrong_secret_is_rejected_and_not_stored()
    {
        var maker = await factory.CreateMakerClientAsync();
        var customerId = await maker.CreateCustomerAsync();
        var body = TestApi.NewWebhookEvent(customerId, 75m, out var eventId);

        var response = await factory.CreateClient().PostWebhookAsync(body, secret: "sahte-anahtar");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var eventCount = await factory.QueryDbAsync(db => db.WebhookEvents.CountAsync(e => e.EventId == eventId));
        Assert.Equal(0, eventCount);
    }

    [Fact]
    public async Task Event_with_expired_timestamp_is_rejected()
    {
        var maker = await factory.CreateMakerClientAsync();
        var customerId = await maker.CreateCustomerAsync();
        var body = TestApi.NewWebhookEvent(customerId, 75m, out _);
        var tenMinutesAgo = DateTimeOffset.UtcNow.AddMinutes(-10).ToUnixTimeSeconds();

        var response = await factory.CreateClient().PostWebhookAsync(body, timestamp: tenMinutesAgo);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}