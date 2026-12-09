using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PatiIz.Api.Contracts;
using PatiIz.Domain.Cases;
using PatiIz.Infrastructure.Persistence;
using PatiIz.IntegrationTests.Infrastructure;

namespace PatiIz.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class DatabaseTests(ContainersFixture containers) : IAsyncLifetime
{
    private PatiIzApiFactory _factory = null!;

    public Task InitializeAsync()
    {
        _factory = new PatiIzApiFactory(containers);
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migrations_apply_on_empty_database_and_can_run_repeatedly()
    {
        var dbName = $"migrate_{Guid.NewGuid():N}";
        await using (var admin = new NpgsqlConnection(containers.DatabaseConnectionString))
        {
            await admin.OpenAsync();
            await Exec(admin, $"CREATE DATABASE {dbName}");
        }

        var cs = new NpgsqlConnectionStringBuilder(containers.DatabaseConnectionString) { Database = dbName }.ToString();
        long expected;
        await using (var probe = CreateContext(cs)) expected = probe.Database.GetMigrations().Count();

        for (var i = 0; i < 3; i++)
        {
            await using var db = CreateContext(cs);
            await db.Database.MigrateAsync();
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        }

        await using var conn = new NpgsqlConnection(cs);
        await conn.OpenAsync();
        Assert.Equal(expected, await Scalar<long>(conn, "SELECT count(*) FROM __ef_migrations_history"));
        Assert.Equal(1L, await Scalar<long>(conn, "SELECT count(*) FROM pg_extension WHERE extname = 'postgis'"));
        Assert.Equal(1L, await Scalar<long>(conn,
            "SELECT count(*) FROM pg_trigger WHERE tgname = 'trg_sightings_require_open_case'"));
    }

    [Fact]
    public async Task Coordinates_are_stored_as_wgs84_with_longitude_x_and_latitude_y()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        // Ankara Kızılay: 39.9208 K, 32.8541 D — X/Y karışırsa enlem 32.85 olarak okunur.
        var c = await ApiClient.ReadAsync<OwnerCaseResponse>(
            await owner.CreateCaseAsync(latitude: 39.9208, longitude: 32.8541));

        await using var conn = await OpenAsync();
        await using var cmd = new NpgsqlCommand(
            "SELECT ST_X(last_seen_location::geometry), ST_Y(last_seen_location::geometry), " +
            "ST_SRID(last_seen_location::geometry) FROM search_cases WHERE id = @id", conn);
        cmd.Parameters.AddWithValue("id", c.Id);
        await using var reader = await cmd.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal(32.8541, reader.GetDouble(0), 6);
        Assert.Equal(39.9208, reader.GetDouble(1), 6);
        Assert.Equal(4326, reader.GetInt32(2));
    }

    [Fact]
    public async Task Database_trigger_rejects_sighting_for_closed_case_even_without_application_code()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var c = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());
        (await owner.Http.PatchAsJsonAsync($"/api/cases/{c.Id}/status",
            new ChangeCaseStatusRequest(CaseStatus.Closed), ApiClient.Json)).EnsureSuccessStatusCode();

        await using var conn = await OpenAsync();
        var ex = await Assert.ThrowsAsync<PostgresException>(() => Exec(conn,
            "INSERT INTO sightings (id, case_id, seen_at_utc, location, status, created_at_utc) " +
            $"VALUES (gen_random_uuid(), '{c.Id}', now(), ST_GeogFromText('SRID=4326;POINT(29.03 40.99)'), 'Pending', now())"));
        Assert.Equal(AppDbContext.CaseNotOpenSqlState, ex.SqlState);
    }

    [Fact]
    public async Task Media_asset_must_belong_to_exactly_one_case_or_sighting()
    {
        var owner = await ApiClient.RegisteredOwnerAsync(_factory);
        var c = await ApiClient.ReadAsync<OwnerCaseResponse>(await owner.CreateCaseAsync());
        var anonymous = await ApiClient.CreateAsync(_factory);
        var s = await ApiClient.ReadAsync<SubmitSightingResponse>(await anonymous.SubmitSightingAsync(c.PublicId));

        await using var conn = await OpenAsync();
        const string insert =
            "INSERT INTO media_assets (id, storage_key, content_type, size_bytes, width, height, created_at_utc, case_id, sighting_id) " +
            "VALUES (gen_random_uuid(), gen_random_uuid()::text, 'image/webp', 1, 1, 1, now(), {0}, {1})";

        var none = await Assert.ThrowsAsync<PostgresException>(() => Exec(conn, string.Format(insert, "NULL", "NULL")));
        Assert.Equal("ck_media_assets_single_owner", none.ConstraintName);

        var both = await Assert.ThrowsAsync<PostgresException>(() =>
            Exec(conn, string.Format(insert, $"'{c.Id}'", $"'{s.Id}'")));
        Assert.Equal("ck_media_assets_single_owner", both.ConstraintName);

        var orphan = await Assert.ThrowsAsync<PostgresException>(() =>
            Exec(conn, string.Format(insert, $"'{Guid.NewGuid()}'", "NULL")));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, orphan.SqlState);

        await Exec(conn, string.Format(insert, $"'{c.Id}'", "NULL"));
        var second = await Assert.ThrowsAsync<PostgresException>(() =>
            Exec(conn, string.Format(insert, $"'{c.Id}'", "NULL")));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, second.SqlState);
    }

    private static AppDbContext CreateContext(string cs) => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseNpgsql(cs, o =>
        {
            o.UseNetTopologySuite();
            o.MigrationsHistoryTable("__ef_migrations_history");
        })
        .UseSnakeCaseNamingConvention()
        .Options);

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var conn = new NpgsqlConnection(containers.DatabaseConnectionString);
        await conn.OpenAsync();
        return conn;
    }

    private static async Task Exec(NpgsqlConnection conn, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<T> Scalar<T>(NpgsqlConnection conn, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        return (T)(await cmd.ExecuteScalarAsync())!;
    }
}
