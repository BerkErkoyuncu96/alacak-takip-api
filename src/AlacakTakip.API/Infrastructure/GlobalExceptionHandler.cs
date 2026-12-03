using AlacakTakip.Application.Common.Exceptions;
using AlacakTakip.Domain.Common;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AlacakTakip.API.Infrastructure;

/// <summary>
/// Tüm hataları tek tip RFC 7807 ProblemDetails yanıtına çevirir. Controller'larda try/catch yok.
/// Beklenmeyen hatalarda (500) iç detay istemciye sızdırılmaz, sadece loglanır.
/// </summary>
internal sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            UnauthorizedException => (StatusCodes.Status401Unauthorized, "Kimlik doğrulama başarısız"),
            ValidationException => (StatusCodes.Status400BadRequest, "Doğrulama hatası"),
            NotFoundException => (StatusCodes.Status404NotFound, "Kayıt bulunamadı"),
            ConflictException => (StatusCodes.Status409Conflict, "Çakışma"),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Kayıt başka bir işlem tarafından değiştirildi"),
            DomainException => (StatusCodes.Status422UnprocessableEntity, "İş kuralı ihlali"),
            _ => (StatusCodes.Status500InternalServerError, "Beklenmeyen bir hata oluştu")
        };

        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Beklenmeyen hata: {Path}", httpContext.Request.Path);

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = status switch
            {
                StatusCodes.Status500InternalServerError => null,
                StatusCodes.Status400BadRequest => "Bir veya daha fazla alan geçersiz.",
                StatusCodes.Status409Conflict when exception is DbUpdateConcurrencyException => "Lütfen kaydı yeniden okuyup tekrar deneyin.",
                _ => exception.Message
            }
        };

        if (exception is ValidationException validation)
        {
            problem.Extensions["errors"] = validation.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
        }

        httpContext.Response.StatusCode = status;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }
}
