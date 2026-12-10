using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PatiIz.Application.Abstractions;
using PatiIz.Domain.Cases;

namespace PatiIz.Application.Cases;

public sealed record PublicCaseCard(
    string PublicId, string PetName, Species Species, string AreaName, DateTime LastSeenAtUtc, DateTime CreatedAtUtc,
    Guid? PhotoId, long ViewCount);

public sealed record PublicCasePage(IReadOnlyList<PublicCaseCard> Items, string? NextCursor);

/// <summary>
/// Herkese açık kayıp ilanları listesi: yalnızca açık ve sahibinin listede göstermeyi seçtiği ilanlar, en yeni önce. Kartta konum yoktur;
/// yalnızca sahibin yazdığı semt/mahalle adı görünür. Sayfalama imleçlidir (created_at, public_id):
/// yeni ilan eklendikçe sayfalar kaymaz ve derin sayfalar OFFSET maliyeti taşımaz.
/// </summary>
public sealed class PublicCaseDirectory(IAppDbContext db)
{
    public const int DefaultPageSize = 24;
    public const int MaxPageSize = 48;
    public const int AreaQueryMinLength = 2;
    public const int AreaQueryMaxLength = 60;

    /// <param name="area">Semt/mahalle araması: büyük-küçük harf ve Türkçe karakter farkı gözetmeden içinde geçen.</param>
    public async Task<PublicCasePage> ListAsync(
        Species? species, string? area, string? cursor, int? pageSize, CancellationToken ct)
    {
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize);
        var query = db.Cases.AsNoTracking().Where(c => c.Status == CaseStatus.Open && c.ListedPublicly);
        if (species is { } s) query = query.Where(c => c.Species == s);
        if (!string.IsNullOrWhiteSpace(area))
        {
            var pattern = "%" + EscapeLike(AreaSearch.Normalize(area)) + "%";
            query = query.Where(c => EF.Functions.Like(c.AreaSearchKey, pattern, "\\"));
        }

        if (cursor is not null)
        {
            if (!TryParseCursor(cursor, out var createdAt, out var publicId))
                throw new ArgumentException("Geçersiz sayfa imleci.", nameof(cursor)); // uç nokta önceden doğrular
            query = query.Where(c => c.CreatedAtUtc < createdAt
                                     || (c.CreatedAtUtc == createdAt && string.Compare(c.PublicId, publicId) < 0));
        }

        var rows = await query
            .OrderByDescending(c => c.CreatedAtUtc).ThenByDescending(c => c.PublicId)
            .Take(size + 1)
            .Select(c => new PublicCaseCard(
                c.PublicId, c.PetName, c.Species, c.AreaName, c.LastSeenAtUtc, c.CreatedAtUtc,
                db.MediaAssets.Where(m => m.CaseId == c.Id).Select(m => (Guid?)m.Id).FirstOrDefault(),
                db.CaseViewCounters.Where(v => v.CaseId == c.Id).Select(v => v.Views).FirstOrDefault()))
            .ToListAsync(ct);

        var hasMore = rows.Count > size;
        var items = hasMore ? rows[..size] : rows;
        return new PublicCasePage(items, hasMore ? CursorOf(items[^1]) : null);
    }

    public static bool IsValidAreaQuery(string area) =>
        area.Trim().Length is >= AreaQueryMinLength and <= AreaQueryMaxLength;

    /// <summary>Kullanıcının yazdığı % ve _ joker değil, düz karakter olarak aranır.</summary>
    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    private static string CursorOf(PublicCaseCard last) =>
        string.Create(CultureInfo.InvariantCulture, $"{last.CreatedAtUtc.Ticks}.{last.PublicId}");

    public static bool IsValidCursor(string cursor) => TryParseCursor(cursor, out _, out _);

    private static bool TryParseCursor(string cursor, out DateTime createdAt, out string publicId)
    {
        createdAt = default;
        publicId = "";
        var dot = cursor.IndexOf('.');
        if (dot <= 0 || !long.TryParse(cursor.AsSpan(0, dot), NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
            || ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks)
            return false;
        publicId = cursor[(dot + 1)..];
        if (!PublicIdGenerator.IsWellFormed(publicId)) return false;
        createdAt = new DateTime(ticks, DateTimeKind.Utc);
        return true;
    }
}
