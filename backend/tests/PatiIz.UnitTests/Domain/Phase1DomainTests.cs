using PatiIz.Application.Notifications;
using PatiIz.Application.Outbox;
using PatiIz.Domain.Cases;
using PatiIz.Domain.Common;
using PatiIz.Domain.Sightings;

namespace PatiIz.UnitTests.Domain;

public sealed class Phase1DomainTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    [Fact]
    public void Open_case_can_be_edited_and_notifications_start_enabled()
    {
        var c = SearchCaseTests.NewCase();
        Assert.True(c.NotifyOnNewSightings);

        c.UpdateDetails(" Pamuk Hanım ", null, "Fatih", Now.AddHours(-1), GeoLocation.Create(41.0151, 28.9795), Now);

        Assert.Equal("Pamuk Hanım", c.PetName);
        Assert.Null(c.Description);
        Assert.Equal(28.9795, c.LastSeenLocation.X); // X = boylam
        Assert.Equal(41.0151, c.LastSeenLocation.Y);
    }

    [Fact]
    public void Closed_case_cannot_be_edited_and_invalid_edit_changes_nothing()
    {
        var c = SearchCaseTests.NewCase();
        Assert.Throws<DomainRuleException>(() =>
            c.UpdateDetails("", null, "Fatih", Now, GeoLocation.Create(41, 29), Now));
        Assert.Equal("Pamuk", c.PetName);

        c.ChangeStatus(CaseStatus.Found, Now);
        Assert.Throws<CaseNotOpenException>(() =>
            c.UpdateDetails("Yeni", null, "Fatih", Now, GeoLocation.Create(41, 29), Now));
        Assert.Throws<CaseNotOpenException>(c.EnsureEditable);
    }

    [Fact]
    public void Reporter_contact_requires_consent_and_records_consent_time()
    {
        var c = SearchCaseTests.NewCase();

        Assert.Throws<DomainRuleException>(() => Sighting.Submit(
            Guid.NewGuid(), c, Now.AddMinutes(-5), GeoLocation.Create(41, 29), null, Now, "+90 555 000 00 00", false));

        var s = Sighting.Submit(Guid.NewGuid(), c, Now.AddMinutes(-5), GeoLocation.Create(41, 29), null, Now,
            "  +90 555 000 00 00 ", true);
        Assert.Equal("+90 555 000 00 00", s.ReporterContact);
        Assert.Equal(Now, s.ContactConsentAtUtc);

        // Boş iletişim bilgisi: rıza kaydı tutulmaz.
        var anonymous = Sighting.Submit(Guid.NewGuid(), c, Now, GeoLocation.Create(41, 29), null, Now, "   ", true);
        Assert.Null(anonymous.ReporterContact);
        Assert.Null(anonymous.ContactConsentAtUtc);
    }

    [Fact]
    public void Retention_erases_contact_and_location()
    {
        var s = Sighting.Submit(Guid.NewGuid(), SearchCaseTests.NewCase(), Now, GeoLocation.Create(41, 29), "not", Now,
            "ihbarci@example.org", true);

        s.EraseContact();
        Assert.Null(s.ReporterContact);
        Assert.Null(s.ContactConsentAtUtc);
        Assert.NotNull(s.Location);

        s.EraseLocation(Now.AddDays(90));
        s.EraseLocation(Now.AddDays(91)); // idempotent: ilk silme zamanı korunur
        Assert.Null(s.Location);
        Assert.Equal(Now.AddDays(90), s.LocationErasedAtUtc);
        Assert.Equal("not", s.Note);
    }

    [Fact]
    public void Notification_state_sends_first_immediately_then_schedules_one_digest()
    {
        var state = new CaseNotificationState(Guid.NewGuid());
        Assert.True(state.CanSendImmediately(Now, Window));

        state.RecordSent(Now, Now);
        Assert.False(state.CanSendImmediately(Now.AddMinutes(5), Window));
        Assert.Equal(Now.AddMinutes(15), state.ScheduleDigest(Now.AddMinutes(5), Window));
        Assert.True(state.IsDigestScheduled);

        // Özet planlıyken pencere dolsa bile anında gönderim yok: ihbar özete girer.
        Assert.False(state.CanSendImmediately(Now.AddMinutes(20), Window));

        state.RecordSent(Now.AddMinutes(15), Now.AddMinutes(10));
        Assert.False(state.IsDigestScheduled);
        Assert.True(state.CanSendImmediately(Now.AddMinutes(30), Window));
    }

    [Fact]
    public void Outbox_message_backs_off_and_gives_up_after_max_attempts()
    {
        var m = OutboxMessage.Create(new SightingDigestDue(Guid.NewGuid()), Now);
        Assert.Equal(Now, m.AvailableAtUtc);
        Assert.Equal("sighting.digest", m.Type);
        Assert.DoesNotContain("token", m.Payload);

        m.MarkFailedAttempt("smtp", Now, maxAttempts: 3);
        Assert.Equal(Now.AddSeconds(10), m.AvailableAtUtc);
        m.MarkFailedAttempt("smtp", Now, maxAttempts: 3);
        Assert.Equal(Now.AddSeconds(20), m.AvailableAtUtc);
        Assert.Null(m.FailedAtUtc);
        m.MarkFailedAttempt("smtp", Now, maxAttempts: 3);
        Assert.Equal(Now, m.FailedAtUtc);
        Assert.Equal(3, m.Attempts);
    }
}
