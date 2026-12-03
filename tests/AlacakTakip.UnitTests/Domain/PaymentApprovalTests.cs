using AlacakTakip.Domain.Common;
using AlacakTakip.Domain.Payments;

namespace AlacakTakip.UnitTests.Domain;

public class PaymentApprovalTests
{
    private static readonly Guid Maker = Guid.CreateVersion7();
    private static readonly Guid Checker = Guid.CreateVersion7();
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Baska_kullanici_onaylayinca_tahsilat_kesinlesir()
    {
        var payment = PendingPayment();

        payment.Approve(Checker, Now);

        Assert.Equal(PaymentStatus.Completed, payment.Status);
        Assert.Equal(Checker, payment.DecidedByUserId);
        Assert.Equal(Now, payment.DecidedAt);
    }

    [Fact]
    public void Kullanici_kendi_girdigi_tahsilati_onaylayamaz()
    {
        var payment = PendingPayment();

        var error = Assert.Throws<DomainException>(() => payment.Approve(Maker, Now));

        Assert.Contains("Dört göz", error.Message);
        Assert.Equal(PaymentStatus.PendingApproval, payment.Status);
    }

    [Fact]
    public void Onaylanmis_tahsilat_tekrar_onaylanamaz()
    {
        var payment = PendingPayment();
        payment.Approve(Checker, Now);

        Assert.Throws<DomainException>(() => payment.Approve(Guid.CreateVersion7(), Now));
    }

    [Fact]
    public void Red_gerekcesiz_yapilamaz()
    {
        var payment = PendingPayment();

        Assert.Throws<DomainException>(() => payment.Reject(Checker, Now, "  "));
        Assert.Equal(PaymentStatus.PendingApproval, payment.Status);
    }

    [Fact]
    public void Reddedilen_tahsilat_gerekcesiyle_saklanir()
    {
        var payment = PendingPayment();

        payment.Reject(Checker, Now, "Dekont tutarı ile uyuşmuyor");

        Assert.Equal(PaymentStatus.Rejected, payment.Status);
        Assert.Equal("Dekont tutarı ile uyuşmuyor", payment.RejectionReason);
    }

    private static Payment PendingPayment() =>
        Payment.Create(Guid.CreateVersion7(), Money.Try(75_000m), PaymentChannel.Manual, Guid.NewGuid().ToString(),
            Now, createdByUserId: Maker, requiresApproval: true);
}