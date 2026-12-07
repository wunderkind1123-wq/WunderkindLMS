using SchoolLms.Application.Services;
using SchoolLms.Domain;

namespace SchoolLms.Tests;

// ===========================================================================
//  Leaderboard fairness (client, 2026-12-07).
//  * Gamifikatsiya: full marks are the class's best behaviour score, at least 300 — pupils above 300
//    no longer all stand at 100%.
//  * Sababli kelmaslik: the first N excused days of the year leave attendance alone; olimpiada /
//    musobaqa (school) marks never count; plain absences always count.
// ===========================================================================

public class LeaderboardFairnessTests
{
    [Fact]
    public void Sinf_toliq_bali_eng_yuqori_ball_kamida_300()
    {
        Assert.Equal(300, LeaderboardService.ClassBehaviourFull([100, 250, 280]));
        Assert.Equal(450, LeaderboardService.ClassBehaviourFull([100, 300, 450]));
        Assert.Equal(300, LeaderboardService.ClassBehaviourFull([]));
    }

    [Fact]
    public void Ballari_300_dan_oshganlar_endi_farqlanadi()
    {
        // Same class, full = 450: 450 → 100%, 330 → 73.3% of the behaviour part.
        var top = LeaderboardService.BaseScore(null, null, null, 450, 450);
        var second = LeaderboardService.BaseScore(null, null, null, 330, 450);
        Assert.Equal(100, top);
        Assert.Equal(73.3, second);

        // The old flat 300 put both at 100.
        Assert.Equal(LeaderboardService.BaseScore(null, null, null, 450), LeaderboardService.BaseScore(null, null, null, 330));
    }

    [Fact]
    public void Sababli_kunlar_chegaragacha_hisobga_olinmaydi()
    {
        // 12 excused days, 2 lessons each; limit 10 → the first 10 days (20 marks) are left out.
        var absences = Enumerable.Range(1, 12)
            .SelectMany(d => Enumerable.Repeat(($"2026-10-{d:00}", AbsenceExcuse.Excused), 2))
            .ToList();

        var (marks, days) = LeaderboardService.Forgiven(absences, 10);

        Assert.Equal(20, marks);
        Assert.Equal(10, days);
    }

    [Fact]
    public void Eng_oldingi_kunlar_kechiriladi_tartibdan_qatiy_nazar()
    {
        var absences = new[]
        {
            ("2026-11-20", AbsenceExcuse.Excused),
            ("2026-09-10", AbsenceExcuse.Excused),
            ("2026-09-10", AbsenceExcuse.Excused),
        };

        // Limit 1: the earliest day (two lessons on 09-10) is left out, the November one counts.
        Assert.Equal((2, 1), LeaderboardService.Forgiven(absences, 1));
    }

    [Fact]
    public void Olimpiada_hech_qachon_hisoblanmaydi_sababsiz_doim_hisoblanadi()
    {
        var absences = new[]
        {
            ("2026-10-01", AbsenceExcuse.School),
            ("2026-10-01", AbsenceExcuse.School),
            ("2026-10-02", AbsenceExcuse.None),
            ("2026-10-03", AbsenceExcuse.Excused),
        };

        // Limit 0: excused counts as a plain absence; the two olympiad marks are still left out.
        Assert.Equal((2, 0), LeaderboardService.Forgiven(absences, 0));
        // Limit 10: the excused day is left out too; the plain absence never is.
        Assert.Equal((3, 1), LeaderboardService.Forgiven(absences, 10));
    }
}
