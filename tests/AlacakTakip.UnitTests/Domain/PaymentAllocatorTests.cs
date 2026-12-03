using AlacakTakip.Domain.Common;
using AlacakTakip.Domain.Invoices;
using AlacakTakip.Domain.Payments;
using AlacakTakip.Domain.Services;

namespace AlacakTakip.UnitTests.Domain;

public class PaymentAllocatorTests
{
    private static readonly Guid CustomerId = Guid.CreateVersion7();
    private static readonly DateOnly Today = new(2026, 11, 22);

    [Fact]
    public void Tahsilat_vadesi_en_eski_faturadan_baslayarak_dagitilir()
    {
        var newer = Invoice.Create(CustomerId, "F-002", Money.Try(500m), Today.AddDays(-10), Today.AddDays(20));
        var older = Invoice.Create(CustomerId, "F-001", Money.Try(300m), Today.AddDays(-40), Today.AddDays(-10));
        var payment = CompletedPayment(400m);

        var unapplied = PaymentAllocator.Allocate(payment, [newer, older], Today);

        Assert.Equal(InvoiceStatus.Paid, older.Status);
        Assert.Equal(InvoiceStatus.PartiallyPaid, newer.Status);
        Assert.Equal(Money.Try(400m), newer.RemainingAmount);
        Assert.True(unapplied.IsZero);
        Assert.Equal(2, payment.Allocations.Count);
    }

    [Fact]
    public void Mahsup_satirlari_FIFO_sirasiyla_numaralanir()
    {
        var newer = Invoice.Create(CustomerId, "F-002", Money.Try(500m), Today.AddDays(-10), Today.AddDays(20));
        var older = Invoice.Create(CustomerId, "F-001", Money.Try(300m), Today.AddDays(-40), Today.AddDays(-10));
        var payment = CompletedPayment(800m);

        PaymentAllocator.Allocate(payment, [newer, older], Today);

        var ordered = payment.Allocations.OrderBy(a => a.Sequence).ToList();
        Assert.Equal([1, 2], ordered.Select(a => a.Sequence));
        Assert.Equal(older.Id, ordered[0].InvoiceId); // vadesi en eski olan ilk sırada
        Assert.Equal(newer.Id, ordered[1].InvoiceId);
    }

    [Fact]
    public void Fazla_odeme_uygulanamayan_tutar_olarak_doner()
    {
        var invoice = Invoice.Create(CustomerId, "F-003", Money.Try(100m), Today, Today.AddDays(30));
        var payment = CompletedPayment(150m);

        var unapplied = PaymentAllocator.Allocate(payment, [invoice], Today);

        Assert.Equal(Money.Try(50m), unapplied);
        Assert.True(invoice.IsFullyPaid);
    }

    [Fact]
    public void Onay_bekleyen_tahsilat_mahsup_edilemez()
    {
        var invoice = Invoice.Create(CustomerId, "F-004", Money.Try(100m), Today, Today.AddDays(30));
        var payment = Payment.Create(CustomerId, Money.Try(100m), PaymentChannel.Manual, "key-pending",
            DateTimeOffset.UtcNow, createdByUserId: Guid.CreateVersion7(), requiresApproval: true);

        Assert.Throws<DomainException>(() => PaymentAllocator.Allocate(payment, [invoice], Today));
    }

    private static Payment CompletedPayment(decimal amount) =>
        Payment.Create(CustomerId, Money.Try(amount), PaymentChannel.Manual, Guid.NewGuid().ToString(),
            DateTimeOffset.UtcNow, createdByUserId: null, requiresApproval: false);
}