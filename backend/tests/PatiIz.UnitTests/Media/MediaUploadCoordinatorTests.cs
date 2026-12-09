using Microsoft.Extensions.Logging;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Common;
using PatiIz.Application.Media;

namespace PatiIz.UnitTests.Media;

public sealed class MediaUploadCoordinatorTests
{
    private static readonly ProcessedImage Image = new([1, 2, 3], "image/webp", 1, 1);

    [Fact]
    public async Task Persists_after_successful_upload_without_deleting()
    {
        var storage = new FakeStorage();
        var sut = new MediaUploadCoordinator(storage, new ListLogger<MediaUploadCoordinator>());

        var result = await sut.StoreThenPersistAsync("cases/a/b.webp", Image, _ => Task.FromResult(42), CancellationToken.None);

        Assert.Equal(42, result);
        Assert.Equal(["cases/a/b.webp"], storage.Puts);
        Assert.Empty(storage.Deletes);
    }

    [Fact]
    public async Task Deletes_object_when_database_step_fails()
    {
        var storage = new FakeStorage();
        var sut = new MediaUploadCoordinator(storage, new ListLogger<MediaUploadCoordinator>());

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.StoreThenPersistAsync<int>(
            "cases/a/b.webp", Image, _ => throw new InvalidOperationException("db down"), CancellationToken.None));

        Assert.Equal(["cases/a/b.webp"], storage.Deletes);
    }

    [Fact]
    public async Task Logs_storage_key_when_compensating_delete_also_fails()
    {
        var storage = new FakeStorage { FailDeletes = true };
        var logger = new ListLogger<MediaUploadCoordinator>();
        var sut = new MediaUploadCoordinator(storage, logger);

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.StoreThenPersistAsync<int>(
            "sightings/x/y.webp", Image, _ => throw new InvalidOperationException("db down"), CancellationToken.None));

        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Error && e.Message.Contains("sightings/x/y.webp"));
    }

    [Fact]
    public async Task Database_step_is_not_cancelled_by_client_disconnect()
    {
        var storage = new FakeStorage();
        var sut = new MediaUploadCoordinator(storage, new ListLogger<MediaUploadCoordinator>());
        using var requestAborted = new CancellationTokenSource();

        CancellationToken seen = default;
        await sut.StoreThenPersistAsync("cases/a/b.webp", Image, token =>
        {
            requestAborted.Cancel(); // istemci commit sırasında bağlantıyı koparır
            seen = token;
            return Task.FromResult(1);
        }, requestAborted.Token);

        Assert.False(seen.CanBeCanceled);
        Assert.Empty(storage.Deletes);
    }

    private sealed class FakeStorage : IMediaStorage
    {
        public List<string> Puts { get; } = [];
        public List<string> Deletes { get; } = [];
        public bool FailDeletes { get; init; }

        public Task PutAsync(string key, Stream content, string contentType, CancellationToken ct)
        {
            Puts.Add(key);
            return Task.CompletedTask;
        }

        public Task<StoredObject?> GetAsync(string key, CancellationToken ct) => Task.FromResult<StoredObject?>(null);

        public Task DeleteAsync(string key, CancellationToken ct)
        {
            if (FailDeletes) throw new StorageUnavailableException("down");
            Deletes.Add(key);
            return Task.CompletedTask;
        }
    }

    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Add((logLevel, formatter(state, exception)));
    }
}
