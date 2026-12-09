using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace PatiIz.Api.Http;

/// <summary>
/// Güvenli olmayan tüm HTTP yöntemlerinde (anonim ihbar dahil) antiforgery token'ını doğrular.
/// Token GET /api/auth/csrf ile alınır ve X-XSRF-TOKEN başlığında gönderilir.
/// Hata durumunda boş 400 yerine ProblemDetails döner.
/// </summary>
public sealed class AntiforgeryFilter(IAntiforgery antiforgery) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var method = context.HttpContext.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method)
            || HttpMethods.IsTrace(method))
            return;

        if (context.ActionDescriptor.EndpointMetadata.OfType<IgnoreAntiforgeryTokenAttribute>().Any())
            return;

        try
        {
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Güvenlik doğrulaması başarısız",
                Detail = "Oturum güvenlik anahtarı eksik veya geçersiz. Sayfayı yenileyip tekrar deneyin.",
                Extensions = { ["code"] = "csrf_failed" },
            })
            { StatusCode = StatusCodes.Status400BadRequest };
        }
    }
}
