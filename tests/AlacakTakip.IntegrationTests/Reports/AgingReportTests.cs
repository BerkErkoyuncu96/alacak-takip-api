using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AlacakTakip.IntegrationTests.Infrastructure;

namespace AlacakTakip.IntegrationTests.Reports;

[Collection(ApiCollection.Name)]
public sealed class AgingReportTests(ApiFactory factory)
{
    [Fact]
    public async Task Buckets_are_correct_and_payment_closes_oldest_invoices_first_and_cache_is_invalidated()
    {
        var client = await factory.CreateMakerClientAsync();
        var customerId = await client.CreateCustomerAsync();
        var today = TestApi.Today;

        // Her yaşlandırma dilimine bir fatura; dilim sınırlarından uzak tarihler.
        await client.CreateInvoiceAsync(customerId, "F-AGING-NOTDUE", 100m, today.AddDays(10));
        await client.CreateInvoiceAsync(customerId, "F-AGING-1-30", 200m, today.AddDays(-10));
        await client.CreateInvoiceAsync(customerId, "F-AGING-31-60", 300m, today.AddDays(-45));
        await client.CreateInvoiceAsync(customerId, "F-AGING-61-90", 400m, today.AddDays(-75));
        await client.CreateInvoiceAsync(customerId, "F-AGING-90PLUS", 500m, today.AddDays(-120));

        var before = await GetAgingRowAsync(client, customerId, today); // bu çağrı sonucu Redis'e yazar
        AssertBuckets(before, notDue: 100, d1To30: 200, d31To60: 300, d61To90: 400, over90: 500, total: 1500);

        // 550 TL → FIFO: önce en eski (90+ gün, 500 TL) kapanır, kalan 50 TL bir sonrakine (61-90) gider.
        var payment = await client.PostPaymentAsync(customerId, 550m, $"it-{Guid.NewGuid():N}");
        await TestApi.EnsureStatusAsync(payment, HttpStatusCode.Created);

        // Aynı parametrelerle tekrar: invalidation çalışmasaydı Redis'teki ESKİ rapor dönerdi.
        var after = await GetAgingRowAsync(client, customerId, today);
        AssertBuckets(after, notDue: 100, d1To30: 200, d31To60: 300, d61To90: 350, over90: 0, total: 950);
    }

    private static async Task<JsonElement> GetAgingRowAsync(HttpClient client, Guid customerId, DateOnly asOfDate)
    {
        var response = await client.GetAsync(
            $"/api/reports/aging?asOfDate={asOfDate:yyyy-MM-dd}&customerId={customerId}&currency=TRY");
        await TestApi.EnsureStatusAsync(response, HttpStatusCode.OK);

        var report = await response.Content.ReadFromJsonAsync<JsonElement>();
        return Assert.Single(report.GetProperty("rows").EnumerateArray(),
            r => r.GetProperty("customerId").GetGuid() == customerId);
    }

    private static void AssertBuckets(
        JsonElement row, decimal notDue, decimal d1To30, decimal d31To60, decimal d61To90, decimal over90, decimal total)
    {
        Assert.Equal(notDue, row.GetProperty("notDue").GetDecimal());
        Assert.Equal(d1To30, row.GetProperty("days1To30").GetDecimal());
        Assert.Equal(d31To60, row.GetProperty("days31To60").GetDecimal());
        Assert.Equal(d61To90, row.GetProperty("days61To90").GetDecimal());
        Assert.Equal(over90, row.GetProperty("over90").GetDecimal());
        Assert.Equal(total, row.GetProperty("totalOutstanding").GetDecimal());
    }
}