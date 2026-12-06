using System.Net;
using System.Text.Json;
using AlacakTakip.IntegrationTests.Infrastructure;

namespace AlacakTakip.IntegrationTests.Reports;

[Collection(ApiCollection.Name)]
public sealed class StatementTests(ApiFactory factory)
{
    [Fact]
    public async Task Running_balance_opening_balance_and_cache_invalidation_are_correct()
    {
        var client = await factory.CreateMakerClientAsync();
        var customerId = await client.CreateCustomerAsync();
        var today = TestApi.Today;

        await client.CreateInvoiceAsync(customerId, "F-EKS-1", 1000m, today.AddDays(30));
        await client.CreateInvoiceAsync(customerId, "F-EKS-2", 500m, today.AddDays(60));
        await TestApi.EnsureStatusAsync(await client.PostPaymentAsync(customerId, 300m), HttpStatusCode.Created);

        // Bugünün ekstresi: devreden 0, hareketler sırayla ve yürüyen bakiye ile.
        var statement = await client.GetStatementAsync(customerId, today, today);

        Assert.Equal(0m, statement.GetProperty("openingBalance").GetDecimal());
        Assert.Equal(1500m, statement.GetProperty("totalDebit").GetDecimal());
        Assert.Equal(300m, statement.GetProperty("totalCredit").GetDecimal());
        Assert.Equal(1200m, statement.GetProperty("closingBalance").GetDecimal());

        var lines = statement.GetProperty("lines").EnumerateArray().ToList();
        Assert.Equal([1000m, 1500m, 1200m], lines.Select(l => l.GetProperty("balance").GetDecimal()));
        Assert.Equal("Payment", lines[^1].GetProperty("source").GetString());

        // Yarının ekstresi: bugünkü tüm hareketler devreden bakiyeye dönüşür, dönem içi hareket yok.
        var tomorrow = await client.GetStatementAsync(customerId, today.AddDays(1), today.AddDays(1));

        Assert.Equal(1200m, tomorrow.GetProperty("openingBalance").GetDecimal());
        Assert.Empty(tomorrow.GetProperty("lines").EnumerateArray());
        Assert.Equal(1200m, tomorrow.GetProperty("closingBalance").GetDecimal());

        // Yeni tahsilat: ekstre önbellekteydi, geçersiz kılınmasaydı eski bakiye dönerdi.
        await TestApi.EnsureStatusAsync(await client.PostPaymentAsync(customerId, 200m), HttpStatusCode.Created);
        var afterPayment = await client.GetStatementAsync(customerId, today, today);

        Assert.Equal(1000m, afterPayment.GetProperty("closingBalance").GetDecimal());
        Assert.Equal(4, afterPayment.GetProperty("lines").GetArrayLength());
    }
}