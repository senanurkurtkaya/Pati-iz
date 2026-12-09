using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace PatiIz.Api.Http;

public static class UploadLimits
{
    /// <summary>5 MB fotoğraf + form alanları için tavan. Kestrel ve multipart sınırları buna göre ayarlanır.</summary>
    public const long MultipartRequestBytes = 6 * 1024 * 1024;

    /// <summary>JSON istekleri için genel gövde sınırı.</summary>
    public const long DefaultRequestBytes = 64 * 1024;
}

/// <summary>
/// Fotoğraflı uçlar için gövde sınırı. Kestrel sınırı (RequestSizeLimit) her durumda uygulanır;
/// bu filtre ek olarak Content-Length bildirilmişse gövdeyi okumadan anlaşılır bir 413 ProblemDetails döner.
/// (Aksi hâlde MVC form okuyucusu sınır aşımını genel bir 400 doğrulama hatasına çevirir.)
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class MultipartUploadLimitAttribute : Attribute, IResourceFilter, IOrderedFilter
{
    public int Order => int.MinValue;

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        var request = context.HttpContext.Request;
        if (request.ContentLength is { } length && length > UploadLimits.MultipartRequestBytes)
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status413PayloadTooLarge,
                Title = "İstek çok büyük",
                Detail = "Fotoğraf en fazla 5 MB olabilir.",
                Extensions = { ["code"] = "payload_too_large" },
            })
            { StatusCode = StatusCodes.Status413PayloadTooLarge };
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
