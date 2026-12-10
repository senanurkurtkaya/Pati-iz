using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PatiIz.Application.Abstractions;
using PatiIz.Application.Cases;
using PatiIz.Application.Common;
using PatiIz.Application.Outbox;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Common;
using PatiIz.Domain.Moderation;
using PatiIz.Domain.Sightings;

namespace PatiIz.Application.Moderation;

public sealed record ModerationDashboard(
    int OpenCases, int ArchivedCases, int RemovedCases, int PendingReports,
    long TotalViews, int CasesLast7Days, int SightingsLast7Days);

public sealed record ModerationReportItem(
    Guid Id, ReportReason Reason, string? Note, DateTime CreatedAtUtc, DateTime? ResolvedAtUtc,
    ReportResolution? Resolution, Guid CaseId, string CasePublicId, string PetName, CaseStatus CaseStatus);

public sealed record ModerationCaseRow(
    Guid Id, string PublicId, string PetName, Species Species, string AreaName, CaseStatus Status,
    DateTime CreatedAtUtc, DateTime ActiveSinceUtc, bool ListedPublicly, long Views, int Sightings,
    int PendingReports, Guid? PhotoId);

public sealed record ModerationCasePage(IReadOnlyList<ModerationCaseRow> Items, int Total, int Page, int PageSize);

/// <summary>
/// Moderatör görünümü. Tam konum, sahip kimliği ve ihbar ayrıntıları gösterilmez; iletişim bilgisi zaten
/// sahibin rızasıyla herkese açık olduğu için doğrulama amacıyla görünür.
/// </summary>
public sealed record ModerationCaseDetail(
    ModerationCaseRow Summary, string? Description, DateTime LastSeenAtUtc, DateTime? ClosedAtUtc,
    string? RemovalReason, string? ContactPhone, string? ContactEmail, IReadOnlyList<ModerationReportItem> Reports);

/// <summary>Ziyaretçi bildirimleri ve moderatör işlemleri. Her işlem moderatörün `sub`'ıyla loglanır.</summary>
public sealed partial class ModerationService(IAppDbContext db, TimeProvider clock, ILogger<ModerationService> logger)
{
    public const int CasePageSize = 50;
    public const int QueryMaxLength = 60;

    /// <summary>Herkese açık "İlanı bildir". Kaldırılmış ilan bildirilemez (404).</summary>
    public async Task SubmitReportAsync(string publicId, ReportReason reason, string? note, CancellationToken ct)
    {
        if (!PublicIdGenerator.IsWellFormed(publicId)) throw CaseService.PublicCaseNotFound();
        var caseId = await db.Cases.Where(c => c.PublicId == publicId && c.Status != CaseStatus.Removed)
            .Select(c => (Guid?)c.Id).SingleOrDefaultAsync(ct) ?? throw CaseService.PublicCaseNotFound();

        db.CaseReports.Add(CaseReport.Submit(Guid.CreateVersion7(), caseId, reason, note, clock.GetUtcNow().UtcDateTime));
        await db.SaveChangesAsync(ct);
    }

    public async Task<ModerationDashboard> DashboardAsync(CancellationToken ct)
    {
        var weekAgo = clock.GetUtcNow().UtcDateTime.AddDays(-7);
        var byStatus = await db.Cases.GroupBy(c => c.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        int Count(CaseStatus s) => byStatus.FirstOrDefault(x => x.Key == s)?.Count ?? 0;
        return new ModerationDashboard(
            Count(CaseStatus.Open), Count(CaseStatus.Archived), Count(CaseStatus.Removed),
            await db.CaseReports.CountAsync(r => r.ResolvedAtUtc == null, ct),
            await db.CaseViewCounters.SumAsync(v => (long?)v.Views, ct) ?? 0,
            await db.Cases.CountAsync(c => c.CreatedAtUtc >= weekAgo, ct),
            await db.Sightings.CountAsync(s => s.CreatedAtUtc >= weekAgo, ct));
    }

    /// <summary>Bekleyenler eskiden yeniye (kuyruk); tümü istenirse yeniden eskiye son 200.</summary>
    public async Task<IReadOnlyList<ModerationReportItem>> ListReportsAsync(bool pendingOnly, CancellationToken ct)
    {
        var query = ProjectReports(pendingOnly
            ? db.CaseReports.Where(r => r.ResolvedAtUtc == null).OrderBy(r => r.CreatedAtUtc)
            : db.CaseReports.OrderByDescending(r => r.CreatedAtUtc));
        return await query.Take(200).ToListAsync(ct);
    }

    /// <param name="query">Hayvan adı, semt ya da ilan kodu (publicId).</param>
    public async Task<ModerationCasePage> ListCasesAsync(string? query, CaseStatus? status, int page, CancellationToken ct)
    {
        page = Math.Max(1, page);
        var cases = db.Cases.AsNoTracking();
        if (status is { } s) cases = cases.Where(c => c.Status == s);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim();
            var pattern = "%" + EscapeLike(AreaSearch.Normalize(q)) + "%";
            cases = cases.Where(c => c.PublicId == q
                                     || EF.Functions.Like(c.AreaSearchKey, pattern, "\\")
                                     || EF.Functions.Like(c.PetName.ToLower(), "%" + EscapeLike(q.ToLowerInvariant()) + "%", "\\"));
        }

        var total = await cases.CountAsync(ct);
        var items = await ProjectRows(cases.OrderByDescending(c => c.CreatedAtUtc).ThenByDescending(c => c.Id))
            .Skip((page - 1) * CasePageSize).Take(CasePageSize).ToListAsync(ct);
        return new ModerationCasePage(items, total, page, CasePageSize);
    }

    public async Task<ModerationCaseDetail> GetCaseAsync(Guid caseId, CancellationToken ct)
    {
        var summary = await ProjectRows(db.Cases.AsNoTracking().Where(c => c.Id == caseId)).SingleOrDefaultAsync(ct)
                      ?? throw CaseService.CaseNotFound();
        var extra = await db.Cases.AsNoTracking().Where(c => c.Id == caseId)
            .Select(c => new { c.Description, c.LastSeenAtUtc, c.ClosedAtUtc, c.RemovalReason, c.ContactPhone, c.ContactEmail })
            .SingleAsync(ct);
        var reports = await ProjectReports(db.CaseReports.Where(r => r.CaseId == caseId).OrderByDescending(r => r.CreatedAtUtc))
            .ToListAsync(ct);
        return new ModerationCaseDetail(summary, extra.Description, extra.LastSeenAtUtc, extra.ClosedAtUtc,
            extra.RemovalReason, extra.ContactPhone, extra.ContactEmail, reports);
    }

    /// <summary>İlanı yayından kaldırır, bekleyen bildirimlerini kapatır ve sahibe gerekçeli e-posta planlar (tek commit).</summary>
    public async Task<ModerationCaseDetail> RemoveCaseAsync(Guid caseId, string reason, string moderatorSub, CancellationToken ct)
    {
        var searchCase = await db.Cases.SingleOrDefaultAsync(c => c.Id == caseId, ct) ?? throw CaseService.CaseNotFound();
        var now = clock.GetUtcNow().UtcDateTime;
        searchCase.RemoveByModerator(reason, moderatorSub, now);
        foreach (var report in await db.CaseReports.Where(r => r.CaseId == caseId && r.ResolvedAtUtc == null).ToListAsync(ct))
            report.Resolve(ReportResolution.CaseRemoved, moderatorSub, now);
        db.OutboxMessages.Add(OutboxMessage.Create(new CaseRemovedNotice(caseId), now));
        await db.SaveChangesAsync(ct);
        LogAction(moderatorSub, "remove", caseId);
        return await GetCaseAsync(caseId, ct);
    }

    public async Task<ModerationCaseDetail> RestoreCaseAsync(Guid caseId, string moderatorSub, CancellationToken ct)
    {
        var searchCase = await db.Cases.SingleOrDefaultAsync(c => c.Id == caseId, ct) ?? throw CaseService.CaseNotFound();
        searchCase.RestoreByModerator(clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(ct);
        LogAction(moderatorSub, "restore", caseId);
        return await GetCaseAsync(caseId, ct);
    }

    /// <summary>Bildirimi "ilan uygun" diye kapatır.</summary>
    public async Task DismissReportAsync(Guid reportId, string moderatorSub, CancellationToken ct)
    {
        var report = await db.CaseReports.SingleOrDefaultAsync(r => r.Id == reportId, ct)
                     ?? throw new NotFoundException("Bildirim bulunamadı.");
        report.Resolve(ReportResolution.Dismissed, moderatorSub, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(ct);
        LogAction(moderatorSub, "dismiss-report", report.CaseId);
    }

    private IQueryable<ModerationReportItem> ProjectReports(IQueryable<CaseReport> reports) =>
        reports.Join(db.Cases, r => r.CaseId, c => c.Id, (r, c) => new ModerationReportItem(
            r.Id, r.Reason, r.Note, r.CreatedAtUtc, r.ResolvedAtUtc, r.Resolution, c.Id, c.PublicId, c.PetName, c.Status));

    private IQueryable<ModerationCaseRow> ProjectRows(IQueryable<SearchCase> cases) =>
        cases.Select(c => new ModerationCaseRow(
            c.Id, c.PublicId, c.PetName, c.Species, c.AreaName, c.Status, c.CreatedAtUtc, c.ActiveSinceUtc,
            c.ListedPublicly,
            db.CaseViewCounters.Where(v => v.CaseId == c.Id).Select(v => v.Views).FirstOrDefault(),
            db.Sightings.Count(s => s.CaseId == c.Id),
            db.CaseReports.Count(r => r.CaseId == c.Id && r.ResolvedAtUtc == null),
            db.MediaAssets.Where(m => m.CaseId == c.Id).Select(m => (Guid?)m.Id).FirstOrDefault()));

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    [LoggerMessage(EventId = 4300, Level = LogLevel.Information,
        Message = "Moderation: {ModeratorSub} performed {Action} on case {CaseId}")]
    private partial void LogAction(string moderatorSub, string action, Guid caseId);
}
