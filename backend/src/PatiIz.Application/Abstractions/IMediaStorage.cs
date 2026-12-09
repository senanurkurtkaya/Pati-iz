namespace PatiIz.Application.Abstractions;

/// <summary>S3 uyumlu özel nesne deposu. Anahtarlar her zaman backend tarafından üretilir.</summary>
public interface IMediaStorage
{
    Task PutAsync(string key, Stream content, string contentType, CancellationToken cancellationToken);

    /// <summary>Nesne yoksa null döner.</summary>
    Task<StoredObject?> GetAsync(string key, CancellationToken cancellationToken);

    Task DeleteAsync(string key, CancellationToken cancellationToken);
}

public sealed record StoredObject(Stream Content, string ContentType, long? Length) : IAsyncDisposable
{
    public ValueTask DisposeAsync() => Content.DisposeAsync();
}
