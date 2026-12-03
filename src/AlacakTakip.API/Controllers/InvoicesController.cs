using AlacakTakip.API.Authentication;
using AlacakTakip.Application.Common.Models;
using AlacakTakip.Application.Invoices;
using AlacakTakip.Application.Invoices.Commands;
using AlacakTakip.Application.Invoices.Queries;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AlacakTakip.API.Controllers;

[ApiController]
[Route("api/invoices")]
public sealed class InvoicesController(ISender sender) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = Roles.CanWrite)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateInvoiceCommand command, CancellationToken cancellationToken)
    {
        var id = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, new { id });
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<InvoiceDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<InvoiceDto> GetById(Guid id, CancellationToken cancellationToken) =>
        await sender.Send(new GetInvoiceByIdQuery(id), cancellationToken);

    [HttpGet]
    [ProducesResponseType<PagedResult<InvoiceDto>>(StatusCodes.Status200OK)]
    public async Task<PagedResult<InvoiceDto>> List([FromQuery] GetInvoicesQuery query, CancellationToken cancellationToken) =>
        await sender.Send(query, cancellationToken);
}