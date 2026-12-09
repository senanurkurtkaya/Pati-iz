using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Common;

namespace PatiIz.Infrastructure.Storage;

/// <summary>MinIO ve diğer S3 uyumlu depolar için adaptör. Bucket özeldir; nesneler yalnız API üzerinden okunur.</summary>
public sealed class S3MediaStorage(IAmazonS3 s3, IOptions<StorageOptions> options) : IMediaStorage
{
    private readonly string _bucket = options.Value.Bucket;

    public async Task PutAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        try
        {
            await s3.PutObjectAsync(new PutObjectRequest
            {
                BucketName = _bucket,
                Key = key,
                InputStream = content,
                ContentType = contentType,
                AutoCloseStream = false,
            }, cancellationToken);
        }
        catch (Exception ex) when (IsStorageFailure(ex))
        {
            throw new StorageUnavailableException("Fotoğraf deposuna şu anda yazılamıyor.", ex);
        }
    }

    public async Task<StoredObject?> GetAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var response = await s3.GetObjectAsync(_bucket, key, cancellationToken);
            return new StoredObject(response.ResponseStream, response.Headers.ContentType, response.ContentLength);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        catch (Exception ex) when (IsStorageFailure(ex))
        {
            throw new StorageUnavailableException("Fotoğraf deposuna şu anda ulaşılamıyor.", ex);
        }
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await s3.DeleteObjectAsync(_bucket, key, cancellationToken);
        }
        catch (Exception ex) when (IsStorageFailure(ex))
        {
            throw new StorageUnavailableException("Fotoğraf deposundan silinemedi.", ex);
        }
    }

    private static bool IsStorageFailure(Exception ex) =>
        ex is AmazonServiceException or AmazonClientException or HttpRequestException or IOException
        || (ex is TaskCanceledException && ex.InnerException is TimeoutException);
}
