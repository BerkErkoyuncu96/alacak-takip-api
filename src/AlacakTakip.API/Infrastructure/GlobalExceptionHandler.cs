using AlacakTakip.Application.Common.Exceptions;
using AlacakTakip.Domain.Common;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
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
    // SQL Server: 2601 = unique index ihlali, 2627 = unique/primary key constraint ihlali.
    private const int SqlUniqueIndexViolation = 2601;
    private const int SqlUniqueConstraintViolation = 2627;

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title, detail) = exception switch
        {
            ValidationException =>
                (StatusCodes.Status400BadRequest, "Doğrulama hatası", "Bir veya daha fazla alan geçersiz."),
            UnauthorizedException =>
                (StatusCodes.Status401Unauthorized, "Kimlik doğrulama başarısız", exception.Message),
            NotFoundException =>
                (StatusCodes.Status404NotFound, "Kayıt bulunamadı", exception.Message),
            ConflictException =>
                (StatusCodes.Status409Conflict, "Çakışma", exception.Message),
            DbUpdateConcurrencyException =>
                (StatusCodes.Status409Conflict, "Kayıt başka bir işlem tarafından değiştirildi", "Lütfen kaydı yeniden okuyup tekrar deneyin."),
            DbUpdateException { InnerException: SqlException { Number: SqlUniqueIndexViolation or SqlUniqueConstraintViolation } } =>
                (StatusCodes.Status409Conflict, "Kayıt zaten mevcut", "Aynı benzersiz değere sahip bir kayıt eşzamanlı olarak oluşturuldu."),
            IdempotencyKeyReuseException =>
                (StatusCodes.Status422UnprocessableEntity, "Idempotency anahtarı yeniden kullanıldı", exception.Message),
            DomainException =>
                (StatusCodes.Status422UnprocessableEntity, "İş kuralı ihlali", exception.Message),
            _ =>
                (StatusCodes.Status500InternalServerError, "Beklenmeyen bir hata oluştu", (string?)null)
        };

        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Beklenmeyen hata: {Path}", httpContext.Request.Path);

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail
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