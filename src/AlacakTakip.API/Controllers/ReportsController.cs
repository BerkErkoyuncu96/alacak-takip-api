using AlacakTakip.Application.Reports;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace AlacakTakip.API.Controllers;

[ApiController]
[Route("api/reports")]
public sealed class ReportsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Yaşlandırma (aging) raporu: açık alacakların vade gruplarına dağılımı.
    /// Örnek: /api/reports/aging?asOfDate=2026-12-03&amp;currency=TRY
    /// </summary>
    [HttpGet("aging")]
    [ProducesResponseType<AgingReportDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public Task<AgingReportDto> Aging([FromQuery] GetAgingReportQuery query, CancellationToken cancellationToken) =>
        sender.Send(query, cancellationToken);
}