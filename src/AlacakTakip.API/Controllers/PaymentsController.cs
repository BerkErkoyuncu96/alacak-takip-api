using AlacakTakip.API.Authentication;
using AlacakTakip.API.Contracts;
using AlacakTakip.Application.Payments;
using AlacakTakip.Application.Payments.Commands;
using AlacakTakip.Application.Payments.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AlacakTakip.API.Controllers;

[ApiController]
[Route("api/payments")]
public sealed class PaymentsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Manuel tahsilat. Aynı Idempotency-Key ile tekrar gelen istek yeni kayıt oluşturmaz,
    /// ilk işlemin sonucunu 200 ile döner (ilk istek 201).
    /// </summary>
    [HttpPost]
    [Authorize(Roles = Roles.CanWrite)]
    [ProducesResponseType<PaymentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<PaymentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create(
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CreatePaymentRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreatePaymentCommand(request.CustomerId, request.Amount, request.Currency, idempotencyKey ?? string.Empty);
        var result = await sender.Send(command, cancellationToken);

        return result.IsDuplicate
            ? Ok(result.Payment)
            : CreatedAtAction(nameof(GetById), new { id = result.Payment.Id }, result.Payment);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<PaymentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<PaymentDto> GetById(Guid id, CancellationToken cancellationToken) =>
        await sender.Send(new GetPaymentByIdQuery(id), cancellationToken);
}