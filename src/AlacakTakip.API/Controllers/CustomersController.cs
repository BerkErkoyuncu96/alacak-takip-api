using AlacakTakip.API.Authentication;
using AlacakTakip.Application.Common.Models;
using AlacakTakip.Application.Customers;
using AlacakTakip.Application.Customers.Commands;
using AlacakTakip.Application.Customers.Queries;
using AlacakTakip.Application.Reports;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AlacakTakip.API.Controllers;

[ApiController]
[Route("api/customers")]
public sealed class CustomersController(ISender sender) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = Roles.CanWrite)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateCustomerCommand command, CancellationToken cancellationToken)
    {
        var id = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<CustomerDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<CustomerDetailDto> GetById(Guid id, CancellationToken cancellationToken) =>
        await sender.Send(new GetCustomerByIdQuery(id), cancellationToken);

    [HttpGet]
    [ProducesResponseType<PagedResult<CustomerListItemDto>>(StatusCodes.Status200OK)]
    public async Task<PagedResult<CustomerListItemDto>> List([FromQuery] GetCustomersQuery query, CancellationToken cancellationToken) =>
        await sender.Send(query, cancellationToken);

    /// <summary>
    /// Hesap ekstresi: devreden bakiye, dönem içi hareketler ve her satırdan sonraki bakiye.
    /// Örnek: /api/customers/{id}/statement?from=2026-12-01&amp;to=2026-12-31&amp;currency=TRY
    /// </summary>
    [HttpGet("{id:guid}/statement")]
    [ProducesResponseType<CustomerStatementDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<CustomerStatementDto> Statement(
        Guid id,
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] string? currency,
        CancellationToken cancellationToken) =>
        await sender.Send(new GetCustomerStatementQuery(id, from, to, currency ?? "TRY"), cancellationToken);
}