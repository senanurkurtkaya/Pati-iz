using PatiIz.Domain.Cases;
using PatiIz.Domain.Common;
using PatiIz.Domain.Sightings;

namespace PatiIz.UnitTests.Domain;

public sealed class SearchCaseTests
{
    private static readonly DateTime Now = new(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);

    public static SearchCase NewCase() => SearchCase.Open(
        Guid.NewGuid(), Guid.NewGuid(), "  Pamuk ", Species.Cat, "Beyaz, mavi tasmalı",
        Now.AddHours(-3), GeoLocation.Create(40.98765, 29.02543), "Kadıköy, Moda", Now);

    [Fact]
    public void Open_creates_open_case_with_shareable_public_id()
    {
        var c = NewCase();

        Assert.Equal(CaseStatus.Open, c.Status);
        Assert.Equal("Pamuk", c.PetName);
        Assert.Null(c.ClosedAtUtc);
        Assert.True(PublicIdGenerator.IsWellFormed(c.PublicId));
    }

    [Fact]
    public void Open_rejects_future_last_seen_and_missing_name()
    {
        Assert.Throws<DomainRuleException>(() => SearchCase.Open(Guid.NewGuid(), Guid.NewGuid(), "Pamuk", Species.Cat,
            null, Now.AddHours(1), GeoLocation.Create(41, 29), "Moda", Now));
        Assert.Throws<DomainRuleException>(() => SearchCase.Open(Guid.NewGuid(), Guid.NewGuid(), "  ", Species.Dog,
            null, Now, GeoLocation.Create(41, 29), "Moda", Now));
    }

    [Theory]
    [InlineData(CaseStatus.Found)]
    [InlineData(CaseStatus.Closed)]
    public void Owner_can_move_open_case_to_found_or_closed(CaseStatus target)
    {
        var c = NewCase();
        c.ChangeStatus(target, Now);

        Assert.Equal(target, c.Status);
        Assert.Equal(Now, c.ClosedAtUtc);
    }

    [Fact]
    public void Closed_case_cannot_be_reopened_or_closed_again()
    {
        var c = NewCase();
        c.ChangeStatus(CaseStatus.Found, Now);

        Assert.Throws<DomainRuleException>(() => c.ChangeStatus(CaseStatus.Open, Now));
        Assert.Throws<CaseNotOpenException>(() => c.ChangeStatus(CaseStatus.Closed, Now));
    }

    [Fact]
    public void Closed_case_rejects_new_sightings()
    {
        var c = NewCase();
        c.ChangeStatus(CaseStatus.Closed, Now);

        Assert.Throws<CaseNotOpenException>(() =>
            Sighting.Submit(Guid.NewGuid(), c, Now, GeoLocation.Create(41, 29), null, Now));
    }

    [Fact]
    public void Sighting_on_open_case_starts_pending_and_can_be_reviewed()
    {
        var s = Sighting.Submit(Guid.NewGuid(), NewCase(), Now.AddMinutes(-10), GeoLocation.Create(40.99, 29.03), " Gördüm ", Now);

        Assert.Equal(SightingStatus.Pending, s.Status);
        Assert.Equal("Gördüm", s.Note);

        s.Review(SightingStatus.Relevant);
        Assert.Equal(SightingStatus.Relevant, s.Status);
    }

    [Fact]
    public void Public_ids_are_random_and_well_formed()
    {
        var ids = Enumerable.Range(0, 1000).Select(_ => PublicIdGenerator.New()).ToHashSet();
        Assert.Equal(1000, ids.Count);
        Assert.All(ids, id => Assert.True(PublicIdGenerator.IsWellFormed(id)));
        Assert.False(PublicIdGenerator.IsWellFormed("../../etc"));
    }
}
