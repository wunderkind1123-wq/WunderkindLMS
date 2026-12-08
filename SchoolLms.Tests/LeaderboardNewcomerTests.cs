using SchoolLms.Application.Services;

namespace SchoolLms.Tests;

// ===========================================================================
//  New pupils on the leaderboard (client, 2026-12-01: a pupil of one week stood 2nd in 5A).
//  Few marks are pulled toward the class average; a pupil under 14 days or (not on a track) under
//  10 marks takes no place and follows the ranked pupils.
// ===========================================================================

public class LeaderboardNewcomerTests
{
    [Fact]
    public void Kam_baho_sinf_ortachasiga_tortiladi()
    {
        // Three 5s in a class whose average is 4: (15 + 5 × 4) ÷ 8 = 4.38, not 5.
        Assert.Equal(4.38, LeaderboardService.Shrunk([5, 5, 5], 4.0));
        // Forty 5s stay close to the pupil's own average.
        Assert.Equal(4.89, LeaderboardService.Shrunk(Enumerable.Repeat(5, 40).ToList(), 4.0));
        // No class average — the plain average; no marks — nothing.
        Assert.Equal(4.67, LeaderboardService.Shrunk([5, 5, 4], null));
        Assert.Null(LeaderboardService.Shrunk([], 4.0));
    }

    [Theory]
    [InlineData(7, false, 20, true)]    // one week in the school
    [InlineData(30, false, 9, true)]    // too few marks
    [InlineData(14, false, 10, false)]  // both conditions met
    [InlineData(30, true, 0, false)]    // a track pupil gets no journal marks — only the days count
    [InlineData(10, true, 0, true)]
    public void Yangi_oquvchi_sharti(int daysIn, bool isTrack, int marks, bool expected) =>
        Assert.Equal(expected, LeaderboardService.IsNewcomer(daysIn, isTrack, marks));

    [Fact]
    public void Yangi_oquvchi_orin_olmaydi_va_oxirida_turadi()
    {
        var rows = new[] { Row("yangi", 95, true), Row("a", 80, false), Row("b", 80, false), Row("c", 70, false) };

        var ranked = LeaderboardService.Rank(rows);

        Assert.Equal(["a", "b", "c", "yangi"], ranked.Select(x => x.Row.StudentId).ToArray());
        Assert.Equal(new int?[] { 1, 1, 3, null }, ranked.Select(x => x.Rank).ToArray());
    }

    private static LeaderboardRow Row(string id, double total, bool isNew) => new(
        id, id, "c1", "5A", 5, [], 4.5, 4.5, 10, false, null, 0, 100, 10, 0, null, 0, 100, 0,
        total, total, isNew, isNew ? 5 : 60);
}
