using System.ComponentModel.DataAnnotations;
using PatiIz.Application.Moderation;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Moderation;

namespace PatiIz.Api.Contracts;

public sealed record RemoveCaseRequest(
    [Required(ErrorMessage = "Kaldırma gerekçesi zorunlu."), MaxLength(SearchCase.RemovalReasonMaxLength)] string Reason);

public sealed record ModerationCaseRowResponse(
    Guid Id, string PublicId, string PetName, Species Species, string AreaName, CaseStatus Status,
    DateTime CreatedAtUtc, DateTime ActiveSinceUtc, bool ListedPublicly, long Views, int Sightings,
    int PendingReports, string? PhotoUrl);

public sealed record ModerationCasePageResponse(
    IReadOnlyList<ModerationCaseRowResponse> Items, int Total, int Page, int PageSize);

public sealed record ModerationCaseDetailResponse(
    ModerationCaseRowResponse Summary, string? Description, DateTime LastSeenAtUtc, DateTime? ClosedAtUtc,
    string? RemovalReason, string? ContactPhone, string? ContactEmail, IReadOnlyList<ModerationReportItem> Reports);

public static class AdminMappings
{
    /// <summary>Moderatör fotoğraf ucu: kaldırılmış ilanların fotoğrafı da görünür.</summary>
    public static ModerationCaseRowResponse ToResponse(this ModerationCaseRow r) => new(
        r.Id, r.PublicId, r.PetName, r.Species, r.AreaName, r.Status, r.CreatedAtUtc, r.ActiveSinceUtc,
        r.ListedPublicly, r.Views, r.Sightings, r.PendingReports,
        r.PhotoId is { } photoId ? $"/api/admin/cases/{r.Id}/photo?v={photoId:N}" : null);

    public static ModerationCaseDetailResponse ToResponse(this ModerationCaseDetail d) => new(
        d.Summary.ToResponse(), d.Description, d.LastSeenAtUtc, d.ClosedAtUtc, d.RemovalReason,
        d.ContactPhone, d.ContactEmail, d.Reports);
}
