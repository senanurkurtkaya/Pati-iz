using PatiIz.Domain.Cases;
using PatiIz.Domain.Common;
using PatiIz.Domain.Moderation;

namespace PatiIz.UnitTests.Domain;

public sealed class Phase3DomainTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("0532 123 45 67", "+905321234567")]
    [InlineData("532 123 45 67", "+905321234567")]
    [InlineData("+90 (532) 123-45-67", "+905321234567")]
    [InlineData("905321234567", "+905321234567")]
    [InlineData("+49 30 1234567", "+49301234567")]
    public void Phone_is_normalized_to_e164(string input, string expected) =>
        Assert.Equal(expected, ContactInfo.NormalizePhone(input));

    [Theory]
    [InlineData("12")]
    [InlineData("0532 123 45")]
    [InlineData("+90 532 123 45 678")]
    [InlineData("0532-ABC-4567")]
    [InlineData("+1234567890123456")]
    public void Invalid_phone_is_rejected(string input) =>
        Assert.Throws<DomainRuleException>(() => ContactInfo.NormalizePhone(input));

    [Theory]
    [InlineData("sahip@example")]
    [InlineData("iki@@example.com")]
    [InlineData("bosluk var@example.com")]
    public void Invalid_email_is_rejected(string input) =>
        Assert.Throws<DomainRuleException>(() => ContactInfo.NormalizeEmail(input));

    [Theory]
    [InlineData("Kadıköy, Moda", "kadikoy, moda")]
    [InlineData("İSTANBUL Şişli", "istanbul sisli")]
    [InlineData("  Çağlayan Ünalan Öz  ", "caglayan unalan oz")]
    [InlineData("Âşıkveysel", "asikveysel")]
    public void Area_search_key_folds_case_and_turkish_letters(string input, string expected) =>
        Assert.Equal(expected, AreaSearch.Normalize(input));

    [Fact]
    public void Sql_translate_tables_line_up()
    {
        Assert.Equal(AreaSearch.SqlTranslateFrom.Length, AreaSearch.SqlTranslateTo.Length);
        Assert.Equal("kadikoy, moda", SearchCaseTests.NewCase().AreaSearchKey);
    }

    [Fact]
    public void New_case_is_listed_and_starts_its_confirmation_period()
    {
        var c = SearchCaseTests.NewCase();
        Assert.True(c.ListedPublicly);
        Assert.Equal(c.CreatedAtUtc, c.ActiveSinceUtc);
        Assert.False(c.HasPublicContact);
    }

    [Fact]
    public void Contact_needs_consent_and_keeps_first_consent_time_while_unchanged()
    {
        var c = SearchCaseTests.NewCase();
        Assert.Throws<DomainRuleException>(() => c.SetContact("0532 123 45 67", null, consent: false, Now));

        c.SetContact("0532 123 45 67", null, consent: true, Now);
        Assert.True(c.HasPublicContact);
        c.SetContact("+90 532 123 45 67", null, consent: true, Now.AddDays(1));
        Assert.Equal(Now, c.ContactConsentAtUtc);

        c.SetContact(null, "  ", consent: false, Now.AddDays(2));
        Assert.Null(c.ContactPhone);
        Assert.Null(c.ContactConsentAtUtc);
    }

    [Fact]
    public void Archive_then_confirm_reopens_with_a_new_period()
    {
        var c = SearchCaseTests.NewCase();
        c.MarkStaleReminderSent(Now.AddDays(60));
        c.Archive(Now.AddDays(90));
        Assert.Equal(CaseStatus.Archived, c.Status);
        Assert.NotNull(c.ClosedAtUtc);
        Assert.Throws<CaseNotOpenException>(() => c.EnsureAcceptsSightings());
        Assert.Throws<CaseNotOpenException>(() => c.EnsureEditable());

        c.ConfirmStillSearching(Now.AddDays(100));
        Assert.Equal(CaseStatus.Open, c.Status);
        Assert.Null(c.ClosedAtUtc);
        Assert.Equal(Now.AddDays(100), c.ActiveSinceUtc);
        Assert.Null(c.StaleReminderSentAtUtc);
    }

    [Fact]
    public void Archived_case_can_still_be_marked_found()
    {
        var c = SearchCaseTests.NewCase();
        c.Archive(Now);
        c.ChangeStatus(CaseStatus.Found, Now.AddDays(1));
        Assert.Equal(CaseStatus.Found, c.Status);
        Assert.Throws<CaseNotOpenException>(() => c.ConfirmStillSearching(Now.AddDays(2)));
    }

    [Theory]
    [InlineData(CaseStatus.Archived)]
    [InlineData(CaseStatus.Removed)]
    [InlineData(CaseStatus.Open)]
    public void Owner_cannot_set_lifecycle_statuses_directly(CaseStatus target) =>
        Assert.Throws<DomainRuleException>(() => SearchCaseTests.NewCase().ChangeStatus(target, Now));

    [Fact]
    public void Moderator_removal_needs_a_reason_blocks_owner_and_can_be_undone()
    {
        var c = SearchCaseTests.NewCase();
        Assert.Throws<DomainRuleException>(() => c.RemoveByModerator("  ", "mod-1", Now));

        c.RemoveByModerator("Sahte ilan", "mod-1", Now);
        Assert.Equal(CaseStatus.Removed, c.Status);
        Assert.Throws<CaseNotOpenException>(() => c.ConfirmStillSearching(Now));
        Assert.Throws<CaseNotOpenException>(() => c.ChangeStatus(CaseStatus.Found, Now));
        Assert.Throws<DomainRuleException>(() => c.RemoveByModerator("tekrar", "mod-1", Now));

        c.RestoreByModerator(Now.AddHours(1));
        Assert.Equal(CaseStatus.Open, c.Status);
        Assert.Null(c.RemovalReason);
        Assert.Null(c.ClosedAtUtc);
        Assert.Throws<DomainRuleException>(() => c.RestoreByModerator(Now));
    }

    [Fact]
    public void Report_requires_note_for_other_and_resolves_once()
    {
        Assert.Throws<DomainRuleException>(() => CaseReport.Submit(Guid.NewGuid(), Guid.NewGuid(), ReportReason.Other, " ", Now));
        Assert.Throws<DomainRuleException>(() =>
            CaseReport.Submit(Guid.NewGuid(), Guid.NewGuid(), ReportReason.Fake, new string('x', 501), Now));

        var report = CaseReport.Submit(Guid.NewGuid(), Guid.NewGuid(), ReportReason.Fake, "  ", Now);
        Assert.Null(report.Note);
        report.Resolve(ReportResolution.Dismissed, "mod-1", Now);
        report.Resolve(ReportResolution.CaseRemoved, "mod-2", Now.AddHours(1));
        Assert.Equal(ReportResolution.Dismissed, report.Resolution);
        Assert.Equal("mod-1", report.ResolvedBySub);
    }
}
