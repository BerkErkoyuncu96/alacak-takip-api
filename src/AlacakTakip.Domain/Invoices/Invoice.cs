using AlacakTakip.Domain.Common;

namespace AlacakTakip.Domain.Invoices;

/// <summary>
/// Fatura. Ödenen tutar ve durum sadece bu sınıfın metotlarıyla değişebilir (encapsulation);
/// böylece "ödenen tutar fatura tutarını aşamaz" gibi kurallar her zaman korunur.
/// </summary>
public sealed class Invoice : Entity
{
    public Guid CustomerId { get; private set; }
    public string Number { get; private set; } = null!;
    public Money Amount { get; private set; } = null!;
    public Money PaidAmount { get; private set; } = null!;
    public DateOnly IssueDate { get; private set; }
    public DateOnly DueDate { get; private set; }
    public InvoiceStatus Status { get; private set; }

    /// <summary>Optimistic concurrency: aynı faturayı aynı anda iki işlem güncellerse ikincisi hata alır.</summary>
    public byte[] RowVersion { get; private set; } = [];

    public Money RemainingAmount => Amount - PaidAmount;
    public bool IsFullyPaid => RemainingAmount.IsZero;

    private Invoice() { } // EF Core için

    public static Invoice Create(Guid customerId, string number, Money amount, DateOnly issueDate, DateOnly dueDate)
    {
        if (customerId == Guid.Empty)
            throw new DomainException("Fatura bir cariye ait olmalı.");
        if (string.IsNullOrWhiteSpace(number) || number.Trim().Length > 50)
            throw new DomainException("Fatura numarası boş olamaz ve en fazla 50 karakter olabilir.");
        if (!amount.IsPositive)
            throw new DomainException("Fatura tutarı sıfırdan büyük olmalı.");
        if (dueDate < issueDate)
            throw new DomainException("Vade tarihi kesim tarihinden önce olamaz.");

        return new Invoice
        {
            CustomerId = customerId,
            Number = number.Trim(),
            Amount = amount,
            PaidAmount = Money.Zero(amount.Currency),
            IssueDate = issueDate,
            DueDate = dueDate,
            Status = InvoiceStatus.Open
        };
    }

    public void ApplyPayment(Money amount, DateOnly today)
    {
        if (!amount.IsPositive)
            throw new DomainException("Uygulanacak tutar sıfırdan büyük olmalı.");
        if (amount > RemainingAmount)
            throw new DomainException($"Uygulanacak tutar ({amount}) faturanın kalan tutarını ({RemainingAmount}) aşamaz.");

        PaidAmount += amount;
        RefreshStatus(today);
    }

    /// <summary>Durumu ödenen tutara ve bugünün tarihine göre yeniden hesaplar (gün sonu job'ı da bunu çağıracak).</summary>
    public void RefreshStatus(DateOnly today)
    {
        Status = IsFullyPaid ? InvoiceStatus.Paid
            : DueDate < today ? InvoiceStatus.Overdue
            : PaidAmount.IsPositive ? InvoiceStatus.PartiallyPaid
            : InvoiceStatus.Open;
    }
}
