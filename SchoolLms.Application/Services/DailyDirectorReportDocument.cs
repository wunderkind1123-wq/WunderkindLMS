using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace SchoolLms.Application.Services;

// ===========================================================================
//  Kunlik hisobot — the PDF (DailyDirectorReport builds the numbers). No database, no network: a
//  DailyDirectorReportModel in, PDF bytes out, in the weekly report's look (WeeklyReportDocument).
//
//  Order is the director's list (2026-12-01, "Raqamlashtirish"): the day in four figures, what needs
//  attention, then 1. darslar, 2. ustozlar intizomi, 3. baholash sifati, 4. ish reja, 5. oraliq test.
//  Gamification is only "who gave no point" — the entries themselves are no longer printed.
// ===========================================================================

/// <summary>The academic director's daily PDF. See the file header.</summary>
public sealed class DailyDirectorReportDocument(DailyDirectorReportModel m) : IDocument
{
    static DailyDirectorReportDocument()
    {
        // QuestPDF Community — the same licence as ReceiptDocument (docs/ASSUMPTIONS.md).
        QuestPDF.Settings.License = LicenseType.Community;
    }

    private static readonly Color Ink = Color.FromHex("#111827");
    private static readonly Color Muted = Color.FromHex("#6B7280");
    private static readonly Color Line = Color.FromHex("#E5E7EB");
    private static readonly Color Soft = Color.FromHex("#F3F4F6");
    private static readonly Color Accent = Color.FromHex("#FFCC00");
    private static readonly Color AccentSoft = Color.FromHex("#FFF6CC");
    private static readonly Color Dark = Color.FromHex("#111111");
    private static readonly Color Good = Color.FromHex("#047857");
    private static readonly Color Warn = Color.FromHex("#B45309");
    private static readonly Color Bad = Color.FromHex("#B91C1C");
    private static readonly Color BadSoft = Color.FromHex("#FEF2F2");

    private string Day => DailyDirectorReport.Label(m.Date);

    private DailyControl C => m.Ctl;

    public DocumentMetadata GetMetadata() => new()
    {
        Title = $"Kunlik hisobot — {Day}",
        Author = m.SchoolName,
        Language = "uz",
    };

    public DocumentSettings GetSettings() => DocumentSettings.Default;

    public byte[] Render() => this.GeneratePdf();

    /// <summary>"Kunlik_hisobot_16.11.2026.pdf".</summary>
    public static string FileName(DailyDirectorReportModel m) => $"Kunlik_hisobot_{m.Date:dd.MM.yyyy}.pdf";

    public void Compose(IDocumentContainer container)
    {
        container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(0);
            page.DefaultTextStyle(t => t.FontSize(9.5f).FontColor(Ink).LineHeight(1.2f));

            page.Header().ShowOnce().Element(ComposeHeader);
            page.Content().PaddingHorizontal(30).PaddingVertical(16).Element(ComposeBody);
            page.Footer().PaddingHorizontal(30).PaddingBottom(16).Element(ComposeFooter);
        });
    }

    private void ComposeHeader(IContainer c) =>
        c.Column(col =>
        {
            col.Item().Background(Dark).PaddingHorizontal(30).PaddingVertical(18).Column(h =>
            {
                h.Item().Text(m.SchoolName.ToUpperInvariant()).FontSize(9).Bold().FontColor(Accent).LetterSpacing(0.05f);
                h.Item().PaddingTop(4).Text("Kunlik o'quv hisoboti").FontSize(20).Bold().FontColor(Colors.White);
                h.Item().PaddingTop(2).Text($"{Day} · holat {m.GeneratedAt:HH:mm} dagi")
                    .FontSize(10).FontColor(Colors.Grey.Lighten2);
            });
            col.Item().Height(4).Background(Accent);
        });

    private void ComposeBody(IContainer c) =>
        c.Column(col =>
        {
            col.Spacing(14);
            col.Item().Element(ComposeFigures);
            col.Item().Element(ComposeAttention);

            col.Item().Element(x => Part(x, "1. Darslar to'liq o'tildimi"));
            if (m.Lessons.Any(l => l.State != DailyLessonState.Conducted)) col.Item().Element(ComposeNotConducted);
            col.Item().Element(ComposeNoTopic);
            col.Item().Element(ComposeSubstitutions);

            col.Item().Element(x => Part(x, "2. Ustozlar intizomi"));
            col.Item().Element(ComposePresence);
            col.Item().Element(ComposeNoGradesNoPoints);
            if (m.Teachers.Count > 0) col.Item().Element(ComposeTeachers);

            col.Item().Element(x => Part(x, "3. Baholash sifati"));
            col.Item().Element(ComposeSpread);
            col.Item().Element(ComposeUngraded);
            col.Item().Element(ComposeTwos);
            if (m.Classes.Count > 0) col.Item().Element(ComposeClasses);
            if (m.BlockRows.Count > 0) col.Item().Element(ComposeBlockGroups);

            col.Item().Element(x => Part(x, "4. Ish reja"));
            col.Item().Element(ComposePlan);

            col.Item().Element(x => Part(x, "5. Oraliq test (yo'nalish guruhlari)"));
            col.Item().Element(ComposeInterim);

            col.Item().Element(ComposeNote);
        });

    // ------------------------------------------------------------------

    private void ComposeFigures(IContainer c) =>
        c.Row(row =>
        {
            row.Spacing(8);
            Tile(row.RelativeItem(), m.ConductedPercent is { } p ? $"{p}%" : "—", "Darslar o'tildi",
                m.Planned == 0 ? "Bugun jadvalda dars yo'q" : $"{m.Planned} darsdan {m.Conducted} tasi", highlight: true);
            Tile(row.RelativeItem(), m.Missed.ToString(), "O'tilmagan darslar",
                m.Marked > 0 ? $"yana {m.Marked} tasida faqat davomat bor" : "belgi ham, davomat ham yo'q",
                bad: m.Missed > 0);
            Tile(row.RelativeItem(), m.GradeCount.ToString(), "Qo'yilgan baholar",
                m.GradeAverage is { } a ? $"o'rtacha {WeeklyReport.Num(a)}, «2» — {C.Twos.Count} ta" : "bugun baho qo'yilmagan");
            var away = C.Presence.Count(p => p.Status != DailyPresenceStatus.Late);
            var late = C.Presence.Count(p => p.Status == DailyPresenceStatus.Late);
            Tile(row.RelativeItem(), C.PresenceKnown ? (away + late).ToString() : "—", "Kech qolgan / kelmagan",
                C.PresenceKnown ? $"{late} kech qolgan, {away} kelmagan" : "davomat ma'lumoti yo'q",
                bad: C.PresenceKnown && away + late > 0);
        });

    private static void Tile(IContainer c, string value, string label, string note, bool highlight = false, bool bad = false) =>
        c.Background(highlight ? Accent : bad ? BadSoft : Soft).Padding(10).Column(col =>
        {
            col.Item().Text(value).FontSize(20).Bold().FontColor(bad ? Bad : Ink);
            col.Item().Text(label).FontSize(8.5f).SemiBold();
            col.Item().PaddingTop(1).Text(note).FontSize(7.5f).FontColor(highlight ? Ink : Muted);
        });

    /// <summary>The short list the director reads first — one line per section that has a problem.</summary>
    private void ComposeAttention(IContainer c)
    {
        var lines = new List<string>();
        if (m.Missed + m.Marked > 0)
            lines.Add($"O'tilmagan darslar: {m.Missed + m.Marked} ta ({Names(m.Teachers.Where(t => t.Missed + t.Marked > 0).Select(t => t.Name))}).");
        if (m.NoTopic > 0)
            lines.Add($"Mavzusi kiritilmagan darslar: {m.NoTopic} ta ({Names(m.Teachers.Where(t => t.NoTopic > 0).Select(t => t.Name))}).");
        if (C.EmptyLessons.Count > 0) lines.Add($"Bo'sh qolgan darslar: {C.EmptyLessons.Count} ta.");
        var away = C.Presence.Where(p => p.Status != DailyPresenceStatus.Late).ToList();
        if (away.Count > 0) lines.Add($"Kelmagan ustozlar: {Names(away.Select(p => p.Name))}.");
        var late = C.Presence.Where(p => p.Status == DailyPresenceStatus.Late).ToList();
        if (late.Count > 0) lines.Add($"Kech qolgan ustozlar: {Names(late.Select(p => p.Name))}.");
        if (m.NoGrades.Count > 0) lines.Add($"Bugun birorta baho qo'ymagan: {Names(m.NoGrades.Select(t => t.Name))}.");
        if (m.NoPoints.Count > 0) lines.Add($"Gamifikatsiya bali bermagan: {Names(m.NoPoints.Select(t => t.Name))}.");
        var signals = C.GradeSpread.Where(s => s.Signal is not null).ToList();
        if (signals.Count > 0) lines.Add($"Baholash signali ({DailyDirectorReport.WindowDays} kun): {Names(signals.Select(s => s.Teacher))}.");
        if (C.Ungraded.Count > 0)
            lines.Add($"{DailyDirectorReport.WindowDays} kunda baho olmagan o'quvchilar: {C.Ungraded.Sum(u => u.Missing)} ta ({C.Ungraded.Count} sinf × fan).");
        if (C.PlanLags.Count > 0)
            lines.Add($"Ish rejadan orqada: {Names(C.PlanLags.Select(l => l.TeacherName).Distinct())}.");
        if (C.PlanMissing.Count > 0)
            lines.Add($"Ish rejasi yo'q: {Names(C.PlanMissing.Select(l => l.TeacherName).Distinct())}.");
        if (C.InterimMissing.Count > 0)
            lines.Add(C.WeekEnded
                ? $"Bu hafta oraliq test olinmagan: {C.InterimMissing.Count} ta yo'nalish × fan."
                : $"Bu hafta oraliq test hali olinmagan: {C.InterimMissing.Count} ta yo'nalish × fan (hafta tugamagan).");
        if (lines.Count == 0)
            lines.Add(m.Planned == 0 ? "Bugun jadvalda dars bo'lmagan." : "Jiddiy e'tibor talab qiladigan holat yo'q.");

        c.Column(col =>
        {
            col.Item().PaddingBottom(6).Text("E'tibor talab qiladi").FontSize(13).Bold();
            col.Item().BorderLeft(3).BorderColor(m.Missed > 0 ? Bad : Accent).Background(AccentSoft)
                .PaddingVertical(8).PaddingHorizontal(10).Column(list =>
                {
                    list.Spacing(2);
                    foreach (var line in lines)
                        list.Item().Row(r =>
                        {
                            r.ConstantItem(10).Text("•").Bold();
                            r.RelativeItem().Text(line);
                        });
                });
        });
    }

    private static void Part(IContainer c, string title) =>
        c.PaddingTop(6).BorderBottom(2).BorderColor(Accent).PaddingBottom(3).Text(title).FontSize(15).Bold();

    // ------------------------------------------------------------------ 1. Darslar

    private void ComposeNotConducted(IContainer c) =>
        c.Column(col =>
        {
            col.Item().Text($"Jadval: {m.Planned} dars · belgilangan: {m.Conducted} · o'tilmagan: {m.Missed + m.Marked}").FontSize(12).Bold();
            col.Item().PaddingBottom(6).Text("«Dars o'tildi» belgisi qo'yilmagan («yo'qolgan») darslar. «Faqat davomat» — davomat olingan, lekin o'qituvchi darsni o'tildi deb belgilamagan.")
                .FontSize(8).FontColor(Muted);
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(cols =>
                {
                    cols.ConstantColumn(34);
                    cols.RelativeColumn(1.3f);
                    cols.RelativeColumn(2.2f);
                    cols.RelativeColumn(3f);
                    cols.RelativeColumn(1.6f);
                });
                Header(t, "Soat", "Sinf", "Fan", "O'qituvchi", "Holat");
                var i = 0;
                foreach (var l in m.Lessons.Where(l => l.State != DailyLessonState.Conducted)
                             .OrderBy(l => l.State == DailyLessonState.Missed ? 0 : 1).ThenBy(l => l.Period))
                {
                    var bg = i++ % 2 == 0 ? Colors.White : Soft;
                    Cell(t, bg).Text($"{l.Period}");
                    Cell(t, bg).Text(l.OwnerName + Half(l.SubGroup));
                    Cell(t, bg).Text(l.Subject);
                    Cell(t, bg).Text(l.TeacherName);
                    var missed = l.State == DailyLessonState.Missed;
                    Cell(t, bg).Text(missed ? "O'tilmagan" : "Faqat davomat").Bold().FontColor(missed ? Bad : Warn);
                }
            });
        });

    private void ComposeNoTopic(IContainer c) =>
        c.Column(col =>
        {
            col.Item().PaddingBottom(6).Text($"Mavzusi kiritilmagan darslar — {m.NoTopic} ta").FontSize(12).Bold();
            var rows = m.Teachers.Where(t => t.NoTopic > 0).OrderByDescending(t => t.NoTopic).ToList();
            if (rows.Count == 0) { Empty(col, "O'tilgan barcha darslarda mavzu yozilgan."); return; }
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(cols => { cols.RelativeColumn(4f); cols.RelativeColumn(1.4f); cols.RelativeColumn(1.4f); });
                Header(t, "O'qituvchi", "O'tilgan dars", "Mavzusiz");
                var i = 0;
                foreach (var r in rows)
                {
                    var bg = i++ % 2 == 0 ? Colors.White : Soft;
                    Cell(t, bg).Text(r.Name);
                    Cell(t, bg).AlignCenter().Text(r.Held.ToString());
                    Cell(t, bg).AlignCenter().Text(r.NoTopic.ToString()).Bold().FontColor(Bad);
                }
            });
        });

    private void ComposeSubstitutions(IContainer c) =>
        c.Column(col =>
        {
            col.Item().PaddingBottom(6).Text($"Almashtirilgan (zamena) darslar — {C.Substitutions.Count} ta").FontSize(12).Bold();
            if (C.Substitutions.Count == 0) Empty(col, "Bugun o'rindosh bilan o'tilgan dars yo'q.");
            else
                col.Item().Table(t =>
                {
                    t.ColumnsDefinition(cols =>
                    {
                        cols.ConstantColumn(34);
                        cols.RelativeColumn(1.4f);
                        cols.RelativeColumn(1.8f);
                        cols.RelativeColumn(2.4f);
                        cols.RelativeColumn(2.4f);
                        cols.RelativeColumn(1.8f);
                    });
                    Header(t, "Soat", "Sinf", "Fan", "Kelmagan ustoz", "O'rindosh", "Sabab");
                    var i = 0;
                    foreach (var s in C.Substitutions)
                    {
                        var bg = i++ % 2 == 0 ? Colors.White : Soft;
                        Cell(t, bg).Text($"{s.Period}");
                        Cell(t, bg).Text(s.OwnerName);
                        Cell(t, bg).Text(s.Subject);
                        Cell(t, bg).Text(s.AbsentTeacher);
                        Cell(t, bg).Text(s.Substitute);
                        Cell(t, bg).Text(s.Reason ?? "—");
                    }
                });

            col.Item().PaddingTop(10).PaddingBottom(6).Text($"Bo'sh qolgan darslar — {C.EmptyLessons.Count} ta").FontSize(12).Bold();
            if (C.EmptyLessons.Count == 0) { Empty(col, "Ustozi kelmay, o'rindoshsiz qolgan dars yo'q."); return; }
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(cols =>
                {
                    cols.ConstantColumn(34);
                    cols.RelativeColumn(1.4f);
                    cols.RelativeColumn(2f);
                    cols.RelativeColumn(2.6f);
                    cols.RelativeColumn(2.8f);
                });
                Header(t, "Soat", "Sinf", "Fan", "O'qituvchi", "Sabab");
                var i = 0;
                foreach (var l in C.EmptyLessons)
                {
                    var bg = i++ % 2 == 0 ? Colors.White : Soft;
                    Cell(t, bg).Text($"{l.Period}");
                    Cell(t, bg).Text(l.OwnerName);
                    Cell(t, bg).Text(l.Subject);
                    Cell(t, bg).Text(l.TeacherName);
                    Cell(t, bg).Text(l.Why).FontColor(Bad);
                }
            });
        });

    // ------------------------------------------------------------------ 2. Intizom

    private void ComposePresence(IContainer c) =>
        c.Column(col =>
        {
            col.Item().Text("Kech qolgan yoki kelmagan ustozlar").FontSize(12).Bold();
            col.Item().PaddingBottom(6).Text("Bugun darsi bor ustozlar: turniket va «O'qituvchilar davomati» bo'yicha (kechikish — ish boshlanishi yoki birinchi darsdan, qaysi biri erta bo'lsa).")
                .FontSize(8).FontColor(Muted);
            if (!C.PresenceKnown) { Empty(col, "Bugun uchun ustozlar davomati yo'q — turniket ulanmagan va qo'lda belgilanmagan."); return; }
            if (C.Presence.Count == 0) { Empty(col, "Hamma ustoz o'z vaqtida kelgan."); return; }
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(cols =>
                {
                    cols.RelativeColumn(3.4f);
                    cols.RelativeColumn(1.6f);
                    cols.RelativeColumn(1.2f);
                    cols.RelativeColumn(1.2f);
                    cols.RelativeColumn(1.2f);
                    cols.RelativeColumn(1f);
                });
                Header(t, "O'qituvchi", "Holat", "Kutilgan", "Keldi", "Kechikish", "Darslar");
                var i = 0;
                foreach (var p in C.Presence)
                {
                    var bg = i++ % 2 == 0 ? Colors.White : Soft;
                    var late = p.Status == DailyPresenceStatus.Late;
                    Cell(t, bg).Text(p.Name);
                    Cell(t, bg).Text(late ? "Kech qoldi" : p.Status == DailyPresenceStatus.Absent ? "Kelmadi" : "Kelmagan (qayd yo'q)")
                        .Bold().FontColor(late ? Warn : Bad);
                    Cell(t, bg).AlignCenter().Text(Or(p.Expected));
                    Cell(t, bg).AlignCenter().Text(Or(p.CheckIn));
                    Cell(t, bg).AlignCenter().Text(late && p.LateMinutes > 0 ? $"{p.LateMinutes} daq" : "—");
                    Cell(t, bg).AlignCenter().Text(p.Lessons.ToString());
                }
            });
        });

    private void ComposeNoGradesNoPoints(IContainer c) =>
        c.Row(row =>
        {
            row.Spacing(12);
            row.RelativeItem().Column(col =>
            {
                col.Item().Text($"Bugun birorta ham baho qo'ymagan — {m.NoGrades.Count}").FontSize(12).Bold();
                col.Item().PaddingBottom(6).Text("Dars o'tgan (yo'nalish guruhlaridan tashqari), lekin bitta ham baho yo'q.").FontSize(8).FontColor(Muted);
                NameList(col, m.NoGrades.Select(t => $"{t.Name} — {t.GradableHeld} dars"), "Hamma ustoz baho qo'ygan.");
            });
            row.RelativeItem().Column(col =>
            {
                col.Item().Text($"Gamifikatsiya bali bermagan — {m.NoPoints.Count}").FontSize(12).Bold();
                col.Item().PaddingBottom(6).Text("Dars o'tgan, lekin bugun birorta o'quvchiga ball (+ yoki −) qo'yilmagan.").FontSize(8).FontColor(Muted);
                NameList(col, m.NoPoints.Select(t => $"{t.Name} — {t.Held} dars"), "Hamma ustoz ball bergan.");
            });
        });

    private void ComposeTeachers(IContainer c) =>
        c.Column(col =>
        {
            col.Item().Text("O'qituvchilar kesimida").FontSize(12).Bold();
            col.Item().PaddingBottom(6).Text("Dars — jadvaldagi darslar (o'rindosh darsi o'rindoshniki). Mavzu — mavzusi yozilgan o'tilgan darslar. Ball — bugun qo'ygan gamifikatsiya yozuvlari soni.")
                .FontSize(8).FontColor(Muted);
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(cols =>
                {
                    cols.RelativeColumn(3.4f);
                    cols.RelativeColumn(1f);
                    cols.RelativeColumn(1.1f);
                    cols.RelativeColumn(1.2f);
                    cols.RelativeColumn(1f);
                    cols.RelativeColumn(1f);
                    cols.RelativeColumn(1.1f);
                    cols.RelativeColumn(1f);
                });
                Header(t, "O'qituvchi", "Dars", "O'tildi", "O'tilmagan", "Mavzu", "Baho", "O'rtacha", "Ball");
                var i = 0;
                foreach (var r in m.Teachers)
                {
                    var bg = r.Missed > 0 || r.Idle ? BadSoft : i % 2 == 0 ? Colors.White : Soft;
                    i++;
                    Cell(t, bg).Text(r.Name);
                    Cell(t, bg).AlignCenter().Text(r.Lessons == 0 ? "—" : r.Lessons.ToString());
                    Cell(t, bg).AlignCenter().Text(r.Lessons == 0 && r.Conducted == 0 ? "—" : r.Conducted.ToString()).Bold()
                        .FontColor(r.Lessons > 0 && r.Conducted == r.Lessons ? Good : Ink);
                    Cell(t, bg).AlignCenter().Text(r.Missed == 0 ? "—" : r.Missed.ToString()).Bold().FontColor(r.Missed > 0 ? Bad : Ink);
                    Cell(t, bg).AlignCenter().Text(r.Conducted == 0 ? "—" : $"{r.WithTopic}/{r.Conducted}");
                    Cell(t, bg).AlignCenter().Text(r.Grades == 0 ? "—" : r.Grades.ToString());
                    Cell(t, bg).AlignCenter().Text(r.Average is { } a ? WeeklyReport.Num(a) : "—");
                    Cell(t, bg).AlignCenter().Text(r.GameEntries == 0 ? "—" : r.GameEntries.ToString());
                }
                Cell(t, Accent).Text("Jami").Bold();
                Cell(t, Accent).AlignCenter().Text(m.Planned.ToString()).Bold();
                Cell(t, Accent).AlignCenter().Text(m.Conducted.ToString()).Bold();
                Cell(t, Accent).AlignCenter().Text((m.Missed + m.Marked).ToString()).Bold();
                Cell(t, Accent).AlignCenter().Text($"{m.Teachers.Sum(r => r.WithTopic)}/{m.Conducted}");
                Cell(t, Accent).AlignCenter().Text(m.GradeCount.ToString()).Bold();
                Cell(t, Accent).AlignCenter().Text(m.GradeAverage is { } ga ? WeeklyReport.Num(ga) : "—").Bold();
                Cell(t, Accent).AlignCenter().Text(m.Teachers.Sum(r => r.GameEntries).ToString()).Bold();
            });
        });

    // ------------------------------------------------------------------ 3. Baholash

    private void ComposeSpread(IContainer c) =>
        c.Column(col =>
        {
            col.Item().Text($"Baholar taqsimoti — ustozlar bo'yicha, oxirgi {DailyDirectorReport.WindowDays} kun").FontSize(12).Bold();
            col.Item().PaddingBottom(6).Text($"Signal ({DailyDirectorReport.SpreadMinMarks} tadan ko'p baho bo'lsa): «5» ulushi 90% va undan yuqori, yoki umuman «2» (yoki «2» ham «3» ham) qo'yilmagan.")
                .FontSize(8).FontColor(Muted);
            if (C.GradeSpread.Count == 0) { Empty(col, "Bu davrda baho qo'yilmagan."); return; }
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(cols =>
                {
                    cols.RelativeColumn(3.2f);
                    for (var k = 0; k < 5; k++) cols.RelativeColumn(0.9f);
                    cols.RelativeColumn(1f);
                    cols.RelativeColumn(2.4f);
                });
                Header(t, "O'qituvchi", "«5»", "«4»", "«3»", "«2»", "Jami", "«5» %", "Signal");
                var i = 0;
                foreach (var r in C.GradeSpread)
                {
                    var bg = r.Signal is not null ? BadSoft : i % 2 == 0 ? Colors.White : Soft;
                    i++;
                    Cell(t, bg).Text(r.Teacher);
                    Cell(t, bg).AlignCenter().Text(Dash(r.Five));
                    Cell(t, bg).AlignCenter().Text(Dash(r.Four));
                    Cell(t, bg).AlignCenter().Text(Dash(r.Three));
                    Cell(t, bg).AlignCenter().Text(Dash(r.Two)).FontColor(r.Two > 0 ? Bad : Ink);
                    Cell(t, bg).AlignCenter().Text(r.Total.ToString()).Bold();
                    Cell(t, bg).AlignCenter().Text($"{r.FivePercent}%");
                    Cell(t, bg).Text(r.Signal ?? "—").FontColor(r.Signal is null ? Muted : Bad).Bold();
                }
            });
        });

    private void ComposeUngraded(IContainer c) =>
        c.Column(col =>
        {
            col.Item().Text($"Oxirgi {DailyDirectorReport.WindowDays} kunda bitta ham baho olmagan o'quvchilar").FontSize(12).Bold();
            col.Item().PaddingBottom(6).Text($"Sinf × fan bo'yicha: shu davrda kamida {DailyDirectorReport.UngradedMinLessons} ta dars o'tilgan, sinfning beshdan biri (kamida 2 o'quvchi) shu fandan baho olmagan. Yo'nalish guruhlari kirmaydi — ularga jurnal bahosi qo'yilmaydi.")
                .FontSize(8).FontColor(Muted);
            if (C.Ungraded.Count == 0) { Empty(col, "Bunday sinf × fan yo'q — ustozlar o'quvchilarni teng so'ramoqda."); return; }
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(cols =>
                {
                    cols.RelativeColumn(2.2f);
                    cols.RelativeColumn(1.1f);
                    cols.RelativeColumn(1.6f);
                    cols.RelativeColumn(0.8f);
                    cols.RelativeColumn(1f);
                    cols.RelativeColumn(4.2f);
                });
                Header(t, "O'qituvchi", "Sinf", "Fan", "Dars", "Baho yo'q", "O'quvchilar");
                var i = 0;
                foreach (var u in C.Ungraded)
                {
                    var bg = i++ % 2 == 0 ? Colors.White : Soft;
                    Cell(t, bg).Text(u.Teacher);
                    Cell(t, bg).Text(u.OwnerName);
                    Cell(t, bg).Text(u.Subject);
                    Cell(t, bg).AlignCenter().Text(u.Lessons.ToString());
                    Cell(t, bg).AlignCenter().Text($"{u.Missing}/{u.Pupils}").Bold().FontColor(Bad);
                    Cell(t, bg).Text(string.Join(", ", u.Names.Take(12)) + (u.Missing > 12 ? $" va yana {u.Missing - 12}" : "")).FontSize(7.5f);
                }
            });
        });

    private void ComposeTwos(IContainer c) =>
        c.Column(col =>
        {
            col.Item().PaddingBottom(6).Text($"Bugungi «2» baholar — {C.Twos.Count} ta").FontSize(12).Bold();
            if (C.Twos.Count == 0) { Empty(col, "Bugun «2» qo'yilmagan."); return; }
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(cols =>
                {
                    cols.RelativeColumn(3f);
                    cols.RelativeColumn(1.3f);
                    cols.RelativeColumn(2f);
                    cols.RelativeColumn(3f);
                    cols.ConstantColumn(34);
                });
                Header(t, "O'quvchi", "Sinf", "Fan", "O'qituvchi", "Soat");
                var i = 0;
                foreach (var r in C.Twos)
                {
                    var bg = i++ % 2 == 0 ? Colors.White : Soft;
                    Cell(t, bg).Text(r.Student);
                    Cell(t, bg).Text(r.ClassName);
                    Cell(t, bg).Text(r.Subject);
                    Cell(t, bg).Text(r.Teacher);
                    Cell(t, bg).AlignCenter().Text(r.Period.ToString());
                }
            });
        });

    private void ComposeClasses(IContainer c) =>
        c.Column(col =>
        {
            col.Item().PaddingBottom(6).Text("Bugungi baholar — sinflar va yo'nalishlar kesimida").FontSize(12).Bold();
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(cols =>
                {
                    cols.RelativeColumn(2.4f);
                    for (var k = 0; k < 6; k++) cols.RelativeColumn(1f);
                });
                Header(t, "Sinf / yo'nalish", "«5»", "«4»", "«3»", "«2»", "Jami", "O'rtacha");
                var i = 0;
                foreach (var r in m.Classes)
                {
                    var bg = i++ % 2 == 0 ? Colors.White : Soft;
                    Cell(t, bg).Text(r.Name);
                    Cell(t, bg).AlignCenter().Text(Dash(r.Five));
                    Cell(t, bg).AlignCenter().Text(Dash(r.Four));
                    Cell(t, bg).AlignCenter().Text(Dash(r.Three));
                    Cell(t, bg).AlignCenter().Text(Dash(r.Two)).FontColor(r.Two > 0 ? Bad : Ink);
                    Cell(t, bg).AlignCenter().Text(Dash(r.Grades)).Bold();
                    Cell(t, bg).AlignCenter().Text(r.Average is { } a ? WeeklyReport.Num(a) : "—").Bold()
                        .FontColor(r.Average is < 3.5 ? Bad : Ink);
                }
            });
        });

    // Bloklar (docs/modules/blocks.md, TZ 6.5): ustoz bo'yicha har guruh alohida qator.
    private void ComposeBlockGroups(IContainer c) =>
        c.Column(col =>
        {
            col.Item().PaddingBottom(6).Text("Blok guruhlari — ustozlar kesimida").FontSize(12).Bold();
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(cols =>
                {
                    cols.RelativeColumn(2.2f);
                    cols.RelativeColumn(2.2f);
                    cols.RelativeColumn(1.4f);
                    for (var k = 0; k < 3; k++) cols.RelativeColumn(1f);
                });
                Header(t, "Ustoz", "Blok", "Guruh", "Darslar", "Baholar", "O'rtacha");
                var i = 0;
                foreach (var r in m.BlockRows)
                {
                    var bg = i++ % 2 == 0 ? Colors.White : Soft;
                    Cell(t, bg).Text(r.Teacher);
                    Cell(t, bg).Text(r.Block);
                    Cell(t, bg).Text(r.Group);
                    Cell(t, bg).AlignCenter().Text(Dash(r.Lessons));
                    Cell(t, bg).AlignCenter().Text(Dash(r.Grades)).Bold();
                    Cell(t, bg).AlignCenter().Text(r.Average is { } a ? WeeklyReport.Num(a) : "—");
                }
            });
        });

    // ------------------------------------------------------------------ 4. Ish reja

    private void ComposePlan(IContainer c) =>
        c.Column(col =>
        {
            col.Item().Text($"Rejadan orqada — {C.PlanLags.Select(l => l.TeacherName).Distinct().Count()} ustoz").FontSize(12).Bold();
            col.Item().PaddingBottom(6).Text("Kutilgan — reja sanasi bugungacha bo'lgan mavzular; o'tilgan — ish rejada belgilangan mavzular.")
                .FontSize(8).FontColor(Muted);
            if (C.PlanLags.Count == 0) Empty(col, "Rejadan orqada qolgan ustoz yo'q.");
            else
                col.Item().Table(t =>
                {
                    t.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn(3f);
                        cols.RelativeColumn(1.4f);
                        cols.RelativeColumn(2f);
                        cols.RelativeColumn(1f);
                        cols.RelativeColumn(1f);
                        cols.RelativeColumn(1f);
                    });
                    Header(t, "O'qituvchi", "Sinf / guruh", "Fan", "O'tilgan", "Kutilgan", "Orqada");
                    var i = 0;
                    foreach (var l in C.PlanLags)
                    {
                        var bg = i++ % 2 == 0 ? Colors.White : Soft;
                        Cell(t, bg).Text(l.TeacherName);
                        Cell(t, bg).Text(l.OwnerName);
                        Cell(t, bg).Text(l.SubjectName);
                        Cell(t, bg).AlignCenter().Text(l.Passed.ToString());
                        Cell(t, bg).AlignCenter().Text(l.Expected.ToString());
                        Cell(t, bg).AlignCenter().Text($"{-l.Delta} mavzu").Bold().FontColor(Bad);
                    }
                });

            col.Item().PaddingTop(10).PaddingBottom(6)
                .Text($"Ish rejasi mavjud emas — {C.PlanMissing.Select(l => l.TeacherName).Distinct().Count()} ustoz").FontSize(12).Bold();
            if (C.PlanMissing.Count == 0) { Empty(col, "Jadvaldagi barcha darslarning ish rejasi bor."); return; }
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(cols => { cols.RelativeColumn(3f); cols.RelativeColumn(2f); cols.RelativeColumn(4f); });
                Header(t, "O'qituvchi", "Fan", "Sinf / guruhlar");
                var i = 0;
                foreach (var l in C.PlanMissing)
                {
                    var bg = i++ % 2 == 0 ? Colors.White : Soft;
                    Cell(t, bg).Text(l.TeacherName);
                    Cell(t, bg).Text(l.SubjectName);
                    Cell(t, bg).Text(string.Join(", ", l.Owners));
                }
            });
        });

    // ------------------------------------------------------------------ 5. Oraliq test

    private void ComposeInterim(IContainer c) =>
        c.Column(col =>
        {
            col.Item().PaddingBottom(6).Text("Har yo'nalish guruhi × fan bo'yicha haftada bir marta oraliq test olinishi shart (kuni ixtiyoriy). "
                    + (C.WeekEnded ? "Bugun haftaning oxirgi o'quv kuni." : "Hafta hali tugamagan — «hali olinmagan» testni hafta oxirigacha olish mumkin."))
                .FontSize(8).FontColor(Muted);
            if (C.Interim.Count == 0) { Empty(col, "Bu hafta jadvalda yo'nalish guruhi darsi yo'q."); return; }
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(cols =>
                {
                    cols.RelativeColumn(1.6f);
                    cols.RelativeColumn(2f);
                    cols.RelativeColumn(3.4f);
                    cols.RelativeColumn(1.8f);
                });
                Header(t, "Yo'nalish", "Fan", "O'qituvchi", "Bu hafta");
                var i = 0;
                foreach (var r in C.Interim)
                {
                    var bg = r.TakenOn is null && C.WeekEnded ? BadSoft : i % 2 == 0 ? Colors.White : Soft;
                    i++;
                    Cell(t, bg).Text(r.Group);
                    Cell(t, bg).Text(r.Subject);
                    Cell(t, bg).Text(r.Teachers);
                    if (r.TakenOn is { } d) Cell(t, bg).Text($"Olingan ({d})").FontColor(Good).Bold();
                    else Cell(t, bg).Text(C.WeekEnded ? "Olinmagan" : "Hali olinmagan").FontColor(C.WeekEnded ? Bad : Warn).Bold();
                }
            });
        });

    private void ComposeNote(IContainer c) =>
        c.PaddingTop(4).Text(
                "Izoh: ma'lumotlar elektron jurnal, dars jadvali, davomat, ustozlar davomati, ish reja va oraliq testlardan hisobot tuzilgan vaqtdagi holatda olingan. "
                + "«O'tildi» — o'qituvchi darsni «dars o'tildi» deb belgilagan (maosh hisobi ham shu belgidan). Baholar — shu kun sanasi bilan qo'yilgan baholar.")
            .FontSize(7.5f).FontColor(Muted);

    private void ComposeFooter(IContainer c) =>
        c.BorderTop(1).BorderColor(Line).PaddingTop(6).Row(r =>
        {
            r.RelativeItem().Text($"{m.SchoolName} · Kunlik o'quv hisoboti · {Day}").FontSize(7.5f).FontColor(Muted);
            r.AutoItem().Text(t =>
            {
                t.DefaultTextStyle(s => s.FontSize(7.5f).FontColor(Muted));
                t.CurrentPageNumber();
                t.Span("-bet");
            });
        });

    // ------------------------------------------------------------------

    private static void Header(TableDescriptor t, params string[] titles) =>
        t.Header(h =>
        {
            foreach (var title in titles)
                h.Cell().Background(Dark).PaddingVertical(5).PaddingHorizontal(5)
                    .Text(title).FontColor(Colors.White).Bold().FontSize(8);
        });

    private static IContainer Cell(TableDescriptor t, Color bg) =>
        t.Cell().Background(bg).BorderBottom(1).BorderColor(Line).PaddingVertical(4).PaddingHorizontal(5).AlignMiddle()
            .DefaultTextStyle(s => s.FontSize(8.5f));

    private static void Empty(ColumnDescriptor col, string text) =>
        col.Item().Background(Soft).PaddingVertical(6).PaddingHorizontal(10).Text(text).FontSize(8.5f).FontColor(Good);

    private static void NameList(ColumnDescriptor col, IEnumerable<string> names, string none)
    {
        var list = names.ToList();
        if (list.Count == 0) { Empty(col, none); return; }
        col.Item().Background(BadSoft).PaddingVertical(6).PaddingHorizontal(10).Column(l =>
        {
            l.Spacing(1);
            foreach (var n in list) l.Item().Text("• " + n).FontSize(8.5f);
        });
    }

    /// <summary>"A, B, C va yana 4".</summary>
    private static string Names(IEnumerable<string> names, int max = 6)
    {
        var list = names.Distinct().ToList();
        return string.Join(", ", list.Take(max)) + (list.Count > max ? $" va yana {list.Count - max}" : "");
    }

    private static string Half(int sub) => sub == 0 ? "" : $" ({sub}-guruh)";

    private static string Dash(int n) => n == 0 ? "—" : n.ToString();

    private static string Or(string s) => string.IsNullOrEmpty(s) ? "—" : s;
}
