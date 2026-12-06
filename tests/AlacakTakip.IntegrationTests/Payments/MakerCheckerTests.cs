using System.Net;
using AlacakTakip.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.IntegrationTests.Payments;

[Collection(ApiCollection.Name)]
public sealed class MakerCheckerTests(ApiFactory factory)
{
    [Fact]
    public async Task Large_payment_waits_for_approval_maker_cannot_approve_and_checker_approval_posts_it()
    {
        var maker = await factory.CreateMakerClientAsync();
        var checker = await factory.CreateCheckerClientAsync();
        var customerId = await maker.CreateCustomerAsync();

        var paymentId = await maker.CreatePendingPaymentAsync(customerId);

        // Onay bekleyen tahsilat ledger'a işlenmez ve dışarıya olay yayınlamaz.
        Assert.Equal(0, await LedgerCountAsync(paymentId));
        Assert.Equal(0, await OutboxCountAsync(paymentId));

        // Maker rolünün onay yetkisi yok.
        var makerApproval = await maker.ApprovePaymentAsync(paymentId);
        Assert.Equal(HttpStatusCode.Forbidden, makerApproval.StatusCode);

        var checkerApproval = await checker.ApprovePaymentAsync(paymentId);
        await TestApi.EnsureStatusAsync(checkerApproval, HttpStatusCode.OK);
        Assert.Equal("Completed", (await TestApi.ReadJsonAsync(checkerApproval)).GetProperty("status").GetString());

        Assert.Equal(1, await LedgerCountAsync(paymentId));
        Assert.Equal(1, await OutboxCountAsync(paymentId));
    }

    [Fact]
    public async Task Creator_cannot_approve_own_payment_even_with_approver_role()
    {
        // Admin hem kayıt hem onay yetkisine sahip; dört göz kuralı yine de kendi kaydını onaylamasını engeller.
        var admin = await factory.CreateAdminClientAsync();
        var customerId = await admin.CreateCustomerAsync();
        var paymentId = await admin.CreatePendingPaymentAsync(customerId);

        var response = await admin.ApprovePaymentAsync(paymentId);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(0, await LedgerCountAsync(paymentId));
    }

    [Fact]
    public async Task Two_concurrent_approvals_result_in_exactly_one_posting()
    {
        var maker = await factory.CreateMakerClientAsync();
        var checker = await factory.CreateCheckerClientAsync();
        var customerId = await maker.CreateCustomerAsync();
        var paymentId = await maker.CreatePendingPaymentAsync(customerId);

        var responses = await Task.WhenAll(checker.ApprovePaymentAsync(paymentId), checker.ApprovePaymentAsync(paymentId));

        // Biri onaylar; diğeri ya rowversion çakışması (409) ya da "zaten onaylandı" kuralı (422) ile reddedilir.
        Assert.Equal(1, responses.Count(r => r.IsSuccessStatusCode));
        Assert.Equal(1, await LedgerCountAsync(paymentId));
        Assert.Equal(1, await OutboxCountAsync(paymentId));
    }

    [Fact]
    public async Task Rejected_payment_is_never_posted_and_cannot_be_approved_afterwards()
    {
        var maker = await factory.CreateMakerClientAsync();
        var checker = await factory.CreateCheckerClientAsync();
        var customerId = await maker.CreateCustomerAsync();
        var paymentId = await maker.CreatePendingPaymentAsync(customerId);

        var rejection = await checker.RejectPaymentAsync(paymentId, "Dekont tutarı uyuşmuyor");
        await TestApi.EnsureStatusAsync(rejection, HttpStatusCode.OK);
        Assert.Equal("Rejected", (await TestApi.ReadJsonAsync(rejection)).GetProperty("status").GetString());

        var lateApproval = await checker.ApprovePaymentAsync(paymentId);
        Assert.False(lateApproval.IsSuccessStatusCode);

        Assert.Equal(0, await LedgerCountAsync(paymentId));
        Assert.Equal(0, await OutboxCountAsync(paymentId));
    }

    private Task<int> LedgerCountAsync(Guid paymentId) =>
        factory.QueryDbAsync(db => db.LedgerEntries.CountAsync(e => e.SourceId == paymentId));

    private Task<int> OutboxCountAsync(Guid paymentId) =>
        factory.QueryDbAsync(db => db.OutboxMessages.CountAsync(m => m.Payload.Contains(paymentId.ToString())));
}