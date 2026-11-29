using System.Linq.Expressions;
using AlacakTakip.Domain.Invoices;

namespace AlacakTakip.Application.Invoices.Queries;

/// <summary>
/// Tek bir yerde tanımlı projeksiyon: EF bunu SQL'e çevirir, sadece gereken kolonlar okunur.
/// Kalan tutar da SQL tarafında hesaplanır.
/// </summary>
internal static class InvoiceProjection
{
    public static readonly Expression<Func<Invoice, InvoiceDto>> ToDto = i => new InvoiceDto(
        i.Id,
        i.CustomerId,
        i.Number,
        i.Amount.Amount,
        i.PaidAmount.Amount,
        i.Amount.Amount - i.PaidAmount.Amount,
        i.Amount.Currency,
        i.IssueDate,
        i.DueDate,
        i.Status);
}
