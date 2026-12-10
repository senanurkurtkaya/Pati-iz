using Amazon.S3;
using Npgsql;

namespace PatiIz.IntegrationTests.Infrastructure;

/// <summary>Testlerde API'nin dışından veritabanına ve depoya bakmak için küçük yardımcılar.</summary>
public static class TestDb
{
    public static async Task<T?> ScalarAsync<T>(ContainersFixture containers, string sql, params object[] args)
    {
        await using var conn = new NpgsqlConnection(containers.DatabaseConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        for (var i = 0; i < args.Length; i++) cmd.Parameters.AddWithValue("p" + i, args[i]);
        var value = await cmd.ExecuteScalarAsync();
        return value is null or DBNull ? default : (T)value;
    }

    public static async Task ExecAsync(ContainersFixture containers, string sql, params object[] args)
    {
        await using var conn = new NpgsqlConnection(containers.DatabaseConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        for (var i = 0; i < args.Length; i++) cmd.Parameters.AddWithValue("p" + i, args[i]);
        await cmd.ExecuteNonQueryAsync();
    }

    public static async Task<bool> ObjectExistsAsync(ContainersFixture containers, string key)
    {
        using var s3 = containers.CreateS3Client();
        try
        {
            await s3.GetObjectMetadataAsync(ContainersFixture.Bucket, key);
            return true;
        }
        catch (AmazonS3Exception e) when (e.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }
}
