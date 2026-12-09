using System.ComponentModel.DataAnnotations;

namespace PatiIz.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>S3 uyumlu servis adresi, örn. http://minio:9000. Tarayıcıya hiçbir zaman verilmez.</summary>
    [Required] public string ServiceUrl { get; set; } = "";
    [Required] public string AccessKey { get; set; } = "";
    [Required] public string SecretKey { get; set; } = "";
    [Required] public string Bucket { get; set; } = "";
    public string Region { get; set; } = "us-east-1";
    public bool ForcePathStyle { get; set; } = true;
}
