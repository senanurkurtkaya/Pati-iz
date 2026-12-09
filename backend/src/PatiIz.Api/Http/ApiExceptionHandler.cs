using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PatiIz.Application.Common;
using PatiIz.Domain.Common;

namespace PatiIz.Api.Http;

/// <summary>Uygulama istisnalarını tutarlı ProblemDetails yanıtlarına çevirir.</summary>
public sealed partial class ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title, code, detail) = exception switch
        {
            DomainRuleException e => (400, "Geçersiz istek", e.Code, e.Message),
            InvalidImageException e => (400, "Fotoğraf kabul edilmedi", "invalid_image", e.Message),
            NotFoundException e => (404, "Bulunamadı", "not_found", e.Message),
            CaseNotOpenException e => (409, "Vaka kapalı", "case_not_open", e.Message),
            ConcurrencyConflictException e => (409, "Eşzamanlı güncelleme", "concurrency_conflict", e.Message),
            BadHttpRequestException { StatusCode: 413 } => (413, "İstek çok büyük", "payload_too_large",
                "Gönderilen veri izin verilen boyutu aşıyor."),
            BadHttpRequestException e => (e.StatusCode, "Geçersiz istek", "bad_request", "İstek okunamadı."),
            StorageUnavailableException => (503, "Fotoğraf servisi kullanılamıyor", "storage_unavailable",
                "Fotoğraf servisi şu anda yanıt vermiyor. Lütfen biraz sonra tekrar deneyin."),
            _ when IsDatabaseUnavailable(exception) => (503, "Veritabanı kullanılamıyor", "database_unavailable",
                "Hizmet geçici olarak kullanılamıyor. Lütfen biraz sonra tekrar deneyin."),
            _ => (500, "Beklenmeyen hata", "unexpected_error", "Beklenmeyen bir hata oluştu."),
        };

        if (status >= 500) LogServerError(exception, status, code);

        httpContext.Response.StatusCode = status;
        if (status == 503) httpContext.Response.Headers.RetryAfter = "30";

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = detail,
                Extensions = { ["code"] = code },
            },
        });
    }

    private static bool IsDatabaseUnavailable(Exception ex) => ex switch
    {
        NpgsqlException { IsTransient: true } => true,
        NpgsqlException and not PostgresException => true,
        PostgresException { SqlState: "57P01" or "57P03" or "53300" } => true,
        TimeoutException => true,
        DbUpdateException { InnerException: { } inner } => IsDatabaseUnavailable(inner),
        InvalidOperationException { InnerException: { } inner } => IsDatabaseUnavailable(inner),
        _ => false,
    };

    [LoggerMessage(EventId = 5000, Level = LogLevel.Error, Message = "Request failed with {Status} ({Code})")]
    private partial void LogServerError(Exception ex, int status, string code);
}
