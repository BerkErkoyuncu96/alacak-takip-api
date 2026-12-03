using AlacakTakip.API.Authentication;
using AlacakTakip.Application.Common.Models;
using AlacakTakip.Application.Customers;
using AlacakTakip.Application.Customers.Commands;
using AlacakTakip.Application.Customers.Queries;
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
}