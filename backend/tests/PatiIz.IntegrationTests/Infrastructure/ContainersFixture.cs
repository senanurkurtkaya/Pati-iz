using Amazon.Runtime;
using Amazon.S3;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Testcontainers.PostgreSql;

namespace PatiIz.IntegrationTests.Infrastructure;

/// <summary>Gerçek PostgreSQL/PostGIS ve MinIO konteynerleri; tüm entegrasyon testleri paylaşır.</summary>
public sealed class ContainersFixture : IAsyncLifetime
{
    public const string MinioImage =
        "cgr.dev/chainguard/minio@sha256:a297e7c5e7f9f28dc7915cccf952f9a0acda26a1e22f667a502b1c751eee7096";
    public const string MinioUser = "testroot";
    public const string MinioPassword = "testroot-secret";
    public const string Bucket = "pati-iz-test";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgis/postgis:17-3.5")
        .WithDatabase("patiiz")
        .WithUsername("patiiz")
        .WithPassword("patiiz")
        .Build();

    private readonly IContainer _minio = new ContainerBuilder(MinioImage)
        .WithCommand("server", "/data")
        .WithEnvironment("MINIO_ROOT_USER", MinioUser)
        .WithEnvironment("MINIO_ROOT_PASSWORD", MinioPassword)
        .WithPortBinding(9000, true)
        .WithWaitStrategy(Wait.ForUnixContainer()
            .UntilHttpRequestIsSucceeded(r => r.ForPort(9000).ForPath("/minio/health/ready")))
        .Build();

    public string DatabaseConnectionString => _postgres.GetConnectionString();
    public string MinioUrl => $"http://{_minio.Hostname}:{_minio.GetMappedPublicPort(9000)}";

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _minio.StartAsync());

        using var s3 = CreateS3Client();
        await s3.PutBucketAsync(Bucket);
    }

    public AmazonS3Client CreateS3Client() => new(
        new BasicAWSCredentials(MinioUser, MinioPassword),
        new AmazonS3Config
        {
            ServiceURL = MinioUrl,
            ForcePathStyle = true,
            AuthenticationRegion = "us-east-1",
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        });

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await _minio.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class IntegrationCollection : ICollectionFixture<ContainersFixture>
{
    public const string Name = "integration";
}
