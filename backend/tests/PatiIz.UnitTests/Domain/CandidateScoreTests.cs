using PatiIz.Application.Matching;

namespace PatiIz.UnitTests.Domain;

public sealed class CandidateScoreTests
{
    [Fact]
    public void Same_place_and_time_scores_100() => Assert.Equal(100, CandidateCaseService.ScoreOf(0, 5000, 0));

    [Fact]
    public void Edge_of_radius_and_three_days_later_scores_0() => Assert.Equal(0, CandidateCaseService.ScoreOf(5000, 5000, 72));

    [Theory]
    [InlineData(2500, 0, 70)]  // yarı yarıçap: mesafe cezası 0,3
    [InlineData(0, 36, 80)]    // 1,5 gün: zaman cezası 0,2
    [InlineData(1000, 12, 81)] // 1 − (0,12 + 0,0667) = 0,813
    public void Distance_weighs_60_and_time_40_percent(double meters, double hours, int expected) =>
        Assert.Equal(expected, CandidateCaseService.ScoreOf(meters, 5000, hours));

    [Fact]
    public void Sighting_before_the_loss_is_penalised_twice() =>
        Assert.True(CandidateCaseService.ScoreOf(0, 5000, -6) < CandidateCaseService.ScoreOf(0, 5000, 6));

    [Fact]
    public void Penalties_are_clamped() => Assert.Equal(0, CandidateCaseService.ScoreOf(99_000, 5000, 9_999));
}
