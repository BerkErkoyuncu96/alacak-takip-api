using AlacakTakip.API.Authentication;
using AlacakTakip.API.Contracts;
using AlacakTakip.Application.Common.Models;
using AlacakTakip.Application.Payments;
using AlacakTakip.Application.Payments.Commands;
using AlacakTakip.Application.Payments.Queries;
using AlacakTakip.Domain.Payments;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AlacakTakip.API.Controllers;

[ApiController]
[Route("api/payments")]
public sealed class PaymentsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Manuel tahsilat. Eşik altı: 201 (kesinleşti). Eşik ve üstü: 202 (onay bekliyor).
    /// Aynı Idempotency-Key ile tekrar: 200 ve ilk işlemin sonucu.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = Roles.CanWrite)]
    [ProducesResponseType<PaymentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<PaymentDto>(StatusCodes.Status202Accepted)]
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

        if (result.IsDuplicate)
            return Ok(result.Payment);

        var routeValues = new { id = result.Payment.Id };
        return result.Payment.Status == PaymentStatus.PendingApproval
            ? AcceptedAtAction(nameof(GetById), routeValues, result.Payment)
            : CreatedAtAction(nameof(GetById), routeValues, result.Payment);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<PaymentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<PaymentDto> GetById(Guid id, CancellationToken cancellationToken) =>
        await sender.Send(new GetPaymentByIdQuery(id), cancellationToken);

    /// <summary>Onay kuyruğu.</summary>
    [HttpGet("pending")]
    [Authorize(Roles = Roles.CanApprove)]
    [ProducesResponseType<PagedResult<PendingPaymentDto>>(StatusCodes.Status200OK)]
    public async Task<PagedResult<PendingPaymentDto>> Pending([FromQuery] GetPendingPaymentsQuery query, CancellationToken cancellationToken) =>
        await sender.Send(query, cancellationToken);

    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = Roles.CanApprove)]
    [ProducesResponseType<PaymentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<PaymentDto> Approve(Guid id, CancellationToken cancellationToken) =>
        await sender.Send(new ApprovePaymentCommand(id), cancellationToken);

    [HttpPost("{id:guid}/reject")]
    [Authorize(Roles = Roles.CanApprove)]
    [ProducesResponseType<PaymentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<PaymentDto> Reject(Guid id, RejectPaymentRequest request, CancellationToken cancellationToken) =>
        await sender.Send(new RejectPaymentCommand(id, request.Reason), cancellationToken);
}