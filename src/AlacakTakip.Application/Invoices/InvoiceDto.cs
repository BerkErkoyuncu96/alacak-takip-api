using AlacakTakip.Domain.Invoices;

namespace AlacakTakip.Application.Invoices;

public sealed record InvoiceDto(
    Guid Id,
    Guid CustomerId,
    string Number,
    decimal Amount,
    decimal PaidAmount,
    decimal RemainingAmount,
    string Currency,
    DateOnly IssueDate,
    DateOnly DueDate,
    InvoiceStatus Status);
