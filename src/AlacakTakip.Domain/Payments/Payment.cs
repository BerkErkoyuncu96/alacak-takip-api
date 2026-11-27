using AlacakTakip.Domain.Common;

namespace AlacakTakip.Domain.Payments;

/// <summary>
/// Tahsilat. IdempotencyKey veritabanında unique olacak: aynı istek iki kez gelirse
/// ikinci kayıt oluşamaz (Faz 4'teki webhook ve Idempotency-Key header'ı buna dayanır).
/// </summary>
public sealed class Payment : Entity
{
    private readonly List<PaymentAllocation> _allocations = [];

    public Guid CustomerId { get; private set; }
    public Money Amount { get; private set; } = null!;
    public DateTimeOffset ReceivedAt { get; private set; }
    public PaymentChannel Channel { get; private set; }
    public string IdempotencyKey { get; private set; } = null!;
    public PaymentStatus Status { get; private set; }

    public IReadOnlyCollection<PaymentAllocation> Allocations => _allocations.AsReadOnly();

    /// <summary>Henüz hiçbir faturaya mahsup edilmemiş kısım (avans / fazla ödeme).</summary>
    public Money UnappliedAmount => _allocations.Aggregate(Amount, (remaining, a) => remaining - a.Amount);

    private Payment() { } // EF Core için

    public static Payment Create(
        Guid customerId,
        Money amount,
        PaymentChannel channel,
        string idempotencyKey,
        DateTimeOffset receivedAt,
        bool requiresApproval)
    {
        if (customerId == Guid.Empty)
            throw new DomainException("Tahsilat bir cariye ait olmalı.");
        if (!amount.IsPositive)
            throw new DomainException("Tahsilat tutarı sıfırdan büyük olmalı.");
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 100)
            throw new DomainException("Idempotency anahtarı boş olamaz ve en fazla 100 karakter olabilir.");

        return new Payment
        {
            CustomerId = customerId,
            Amount = amount,
            Channel = channel,
            IdempotencyKey = idempotencyKey.Trim(),
            ReceivedAt = receivedAt,
            Status = requiresApproval ? PaymentStatus.PendingApproval : PaymentStatus.Completed
        };
    }

    internal void AddAllocation(Guid invoiceId, Money amount)
    {
        if (Status != PaymentStatus.Completed)
            throw new DomainException("Sadece kesinleşmiş tahsilat faturalara mahsup edilebilir.");
        if (!amount.IsPositive || amount > UnappliedAmount)
            throw new DomainException($"Mahsup tutarı ({amount}) tahsilatın kalan tutarını ({UnappliedAmount}) aşamaz.");

        _allocations.Add(PaymentAllocation.Create(Id, invoiceId, amount));
    }
}
