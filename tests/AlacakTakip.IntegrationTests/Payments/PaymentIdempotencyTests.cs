using System.Net;
using AlacakTakip.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.IntegrationTests.Payments;

[Collection(ApiCollection.Name)]
public sealed class PaymentIdempotencyTests(ApiFactory factory)
{
    [Fact]
    public async Task Same_key_sent_20_times_concurrently_creates_exactly_one_payment_ledger_entry_and_outbox_message()
    {
        var client = await factory.CreateMakerClientAsync();
        var customerId = await client.CreateCustomerAsync();
        await client.CreateInvoiceAsync(customerId, "F-IDEM-1", 1000m, TestApi.Today.AddDays(30));
        var key = $"it-{Guid.NewGuid():N}";

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 20).Select(_ => client.PostPaymentAsync(customerId, 250m, key)));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(19, responses.Count(r => r.StatusCode == HttpStatusCode.OK));

        var ids = await Task.WhenAll(responses.Select(TestApi.ReadIdAsync));
        var paymentId = Assert.Single(ids.Distinct());

        // HTTP yanıtı yetmez: veritabanında da tek kayıt olmalı.
        var paymentCount = await factory.QueryDbAsync(db => db.Payments.CountAsync(p => p.IdempotencyKey == key));
        var ledgerCount = await factory.QueryDbAsync(db => db.LedgerEntries.CountAsync(e => e.SourceId == paymentId));
        var outboxCount = await factory.QueryDbAsync(db =>
            db.OutboxMessages.CountAsync(m => m.Payload.Contains(paymentId.ToString())));

        Assert.Equal(1, paymentCount);
        Assert.Equal(1, ledgerCount);
        Assert.Equal(1, outboxCount);
    }

    [Fact]
    public async Task Same_key_with_different_amount_is_rejected_with_422()
    {
        var client = await factory.CreateMakerClientAsync();
        var customerId = await client.CreateCustomerAsync();
        var key = $"it-{Guid.NewGuid():N}";

        var first = await client.PostPaymentAsync(customerId, 100m, key);
        var second = await client.PostPaymentAsync(customerId, 999m, key);

        await TestApi.EnsureStatusAsync(first, HttpStatusCode.Created);
        await TestApi.EnsureStatusAsync(second, HttpStatusCode.UnprocessableEntity);

        var paymentCount = await factory.QueryDbAsync(db => db.Payments.CountAsync(p => p.IdempotencyKey == key));
        Assert.Equal(1, paymentCount);
    }
}