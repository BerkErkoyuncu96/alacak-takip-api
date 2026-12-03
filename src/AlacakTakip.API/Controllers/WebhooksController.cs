using System.Text;
using System.Text.Json;
using AlacakTakip.API.Contracts;
using AlacakTakip.API.Webhooks;
using AlacakTakip.Application.Webhooks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AlacakTakip.API.Controllers;

/// <summary>
/// Dış ödeme sağlayıcısının bildirimleri. JWT yok (çağıran bir kullanıcı değil, sistem);
/// kimlik doğrulama HMAC imzasıyla yapılır.
/// </summary>
[ApiController]
[Route("api/webhooks")]
[AllowAnonymous]
public sealed class WebhooksController(
    ISender sender,
    WebhookSignatureVerifier verifier,
    WebhookOptions options,
    ILogger<WebhooksController> logger) : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [HttpPost("payments")]
    [ProducesResponseType<WebhookProcessingResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Payments(CancellationToken cancellationToken)
    {
        // İmza HAM gövde üzerinden hesaplanır; bu yüzden gövdeyi model binding'e bırakmadan kendimiz okuyoruz.
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var rawBody = await reader.ReadToEndAsync(cancellationToken);

        var verification = verifier.Verify(
            Request.Headers["X-Signature"].ToString(),
            Request.Headers["X-Timestamp"].ToString(),
            rawBody);

        if (verification != WebhookVerificationResult.Valid)
        {
            logger.LogWarning("Webhook reddedildi: {VerificationResult} (IP: {RemoteIp})",
                verification, HttpContext.Connection.RemoteIpAddress?.ToString());
            return Problem(statusCode: StatusCodes.Status401Unauthorized,
                title: "Webhook imzası doğrulanamadı", detail: verification.ToString());
        }

        PaymentWebhookPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<PaymentWebhookPayload>(rawBody, JsonOptions);
        }
        catch (JsonException)
        {
            payload = null;
        }

        if (payload is null)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Geçersiz webhook gövdesi");

        var command = new ProcessPaymentWebhookCommand(
            options.Provider,
            payload.EventId ?? string.Empty,
            payload.Type ?? string.Empty,
            payload.OccurredAt,
            payload.Data?.CustomerId ?? Guid.Empty,
            payload.Data?.Amount ?? 0,
            payload.Data?.Currency ?? string.Empty,
            rawBody);

        return Ok(await sender.Send(command, cancellationToken));
    }
}