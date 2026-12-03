using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;

namespace AlacakTakip.Application.Common.Behaviors;

/// <summary>
/// Her command/query'yi loglar: adı, içeriği (hassas alanlar maskelenir), süresi ve varsa hata türü.
/// Pipeline'ın en dışında çalışır; doğrulama hataları da dahil her şeyi görür.
/// </summary>
public sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var startedAt = Stopwatch.GetTimestamp();

        logger.LogInformation("{RequestName} başladı {@Request}", requestName, request);

        try
        {
            var response = await next();

            logger.LogInformation("{RequestName} tamamlandı ({ElapsedMs:0.0} ms)",
                requestName, Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);

            return response;
        }
        catch (Exception ex)
        {
            logger.LogWarning("{RequestName} başarısız ({ElapsedMs:0.0} ms): {ErrorType} - {ErrorMessage}",
                requestName, Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds, ex.GetType().Name, ex.Message);
            throw;
        }
    }
}