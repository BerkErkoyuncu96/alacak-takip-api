using AlacakTakip.Application.Common.Abstractions;
using AlacakTakip.Application.Common.Exceptions;
using AlacakTakip.Domain.Customers;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.Application.Customers.Commands;

public sealed record CreateCustomerCommand(string Title, string TaxNumber, string? Iban) : IRequest<Guid>;

public sealed class CreateCustomerValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TaxNumber).NotEmpty().Matches(@"^\d{10,11}$")
            .WithMessage("Vergi numarası 10 (VKN) veya 11 (TCKN) haneli olmalı.");
        RuleFor(x => x.Iban)
            .Must(iban => System.Text.RegularExpressions.Regex.IsMatch(iban!.Replace(" ", "").ToUpperInvariant(), @"^TR\d{24}$"))
            .When(x => !string.IsNullOrWhiteSpace(x.Iban))
            .WithMessage("IBAN 'TR' ile başlayan 26 karakterlik geçerli bir TR IBAN olmalı.");
    }
}

public sealed class CreateCustomerHandler(IApplicationDbContext db, TimeProvider time)
    : IRequestHandler<CreateCustomerCommand, Guid>
{
    public async Task<Guid> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        var taxNumber = request.TaxNumber.Trim();
        if (await db.Customers.AnyAsync(c => c.TaxNumber == taxNumber, cancellationToken))
            throw new ConflictException($"{taxNumber} vergi numaralı cari zaten kayıtlı.");

        var customer = Customer.Create(request.Title, taxNumber, request.Iban, time.GetUtcNow());

        db.Customers.Add(customer);
        await db.SaveChangesAsync(cancellationToken);

        return customer.Id;
    }
}
