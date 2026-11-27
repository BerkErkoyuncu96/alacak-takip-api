namespace AlacakTakip.Domain.Payments;

public enum PaymentStatus
{
    PendingApproval, // maker-checker: eşik üstü manuel tahsilat ikinci onayı bekler (Faz 3)
    Completed,
    Rejected
}
