using AlacakTakip.Domain.Common;

namespace AlacakTakip.Domain.Payments;

/// <summary>
/// Tahsilat. Eşik üstü tutarlar PendingApproval durumunda oluşur ve ancak başka bir kullanıcı
/// (Checker/Admin) onaylayınca kesinleşir: dört göz prensibi. Onay bekleyen tahsilat faturalara
/// mahsup edilmez ve cari hesaba işlenmez.
/// </summary>
public sealed class Payment : Entity
{
    private const int MaxRejectionReasonLength = 500;
    private readonly List<PaymentAllocation> _allocations = [];

    public Guid CustomerId { get; private set; }
    public Money Amount { get; private set; } = null!;
    public DateTimeOffset ReceivedAt { get; private set; }
    public PaymentChannel Channel { get; private set; }
    public string IdempotencyKey { get; private set; } = null!;
    public PaymentStatus Status { get; private set; }

    /// <summary>Tahsilatı giren kullanıcı. Webhook gibi otomatik kanallarda boş olabilir.</summary>
    public Guid? CreatedByUserId { get; private set; }
    public Guid? DecidedByUserId { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public string? RejectionReason { get; private set; }

    /// <summary>Aynı tahsilatın aynı anda iki kez onaylanmasını engeller.</summary>
    public byte[] RowVersion { get; private set; } = [];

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
        Guid? createdByUserId,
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
            CreatedByUserId = createdByUserId,
            Status = requiresApproval ? PaymentStatus.PendingApproval : PaymentStatus.Completed
        };
    }

    public void Approve(Guid deciderUserId, DateTimeOffset now)
    {
        EnsureCanBeDecidedBy(deciderUserId);

        Status = PaymentStatus.Completed;
        DecidedByUserId = deciderUserId;
        DecidedAt = now;
    }

    public void Reject(Guid deciderUserId, DateTimeOffset now, string reason)
    {
        EnsureCanBeDecidedBy(deciderUserId);
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > MaxRejectionReasonLength)
            throw new DomainException($"Red gerekçesi zorunlu ve en fazla {MaxRejectionReasonLength} karakter olabilir.");

        Status = PaymentStatus.Rejected;
        DecidedByUserId = deciderUserId;
        DecidedAt = now;
        RejectionReason = reason.Trim();
    }

    private void EnsureCanBeDecidedBy(Guid deciderUserId)
    {
        if (Status != PaymentStatus.PendingApproval)
            throw new DomainException($"Bu tahsilat onay beklemiyor (durum: {Status}).");
        if (CreatedByUserId == deciderUserId)
            throw new DomainException("Dört göz kuralı: kendi girdiğiniz tahsilatı onaylayamaz veya reddedemezsiniz.");
    }

    internal void AddAllocation(Guid invoiceId, Money amount)
    {
        if (Status != PaymentStatus.Completed)
            throw new DomainException("Sadece kesinleşmiş tahsilat faturalara mahsup edilebilir.");
        if (!amount.IsPositive || amount > UnappliedAmount)
            throw new DomainException($"Mahsup tutarı ({amount}) tahsilatın kalan tutarını ({UnappliedAmount}) aşamaz.");

        _allocations.Add(PaymentAllocation.Create(Id, invoiceId, amount, sequence: _allocations.Count + 1));
    }
}