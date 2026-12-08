using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using SchoolLms.Application.Services;

namespace SchoolLms.Tests;

// ===========================================================================
//  Ish reja yuklash soddalashtirildi (2026-11-30): ustozlar faylni qayta-qayta yuklashga
//  majbur bo'layotgan edi. Endi faqat Mavzu va Sana majburiy; chorak va hafta SANADAN
//  aniqlanadi, fayldagisi mos kelmasa — ogohlantirish. Ta'til kuni — ogohlantirish (eng yaqin
//  chorakka), o'quv yilidan tashqarisi — xato. Sarlavhalar katta-kichik harfsiz, sinonimlari bilan.
// ===========================================================================

public class CurriculumLenientUploadTests
{
    // akademik kalendar: 1-chorak 02.09–04.11, 2-chorak 09.11–29.12, …
    private static readonly (int Quarter, DateOnly Start, DateOnly End)[] Quarters =
    [
        (1, new DateOnly(2026, 9, 2), new DateOnly(2026, 11, 4)),
        (2, new DateOnly(2026, 11, 9), new DateOnly(2026, 12, 29)),
        (3, new DateOnly(2027, 1, 12), new DateOnly(2027, 3, 20)),
        (4, new DateOnly(2027, 3, 30), new DateOnly(2027, 5, 25)),
    ];

    private static readonly string[] Header = CurriculumService.Columns;

    private static (List<CurriculumService.ParsedTopic> Topics, List<string> Errors, List<string> Warnings) Run(params string[][] rows)
    {
        var (parsed, errors) = CurriculumService.ParseRows(rows);
        Assert.Empty(errors);
        return CurriculumService.ResolveDates(parsed, Quarters, new Dictionary<DateOnly, string>());
    }

    // ------------------------------------------------------------------ 1. chorak sanadan

    [Fact]
    public void Chorak_sanaga_mos_kelmasa_sanadagi_chorak_olinadi_va_ogohlantiriladi()
    {
        var (topics, errors, warnings) = Run(Header, ["1", "1", "1", "10.11", "", "Ot", "1", "", ""]);
        Assert.Empty(errors);
        Assert.Equal("2-qator: chorak 1→2 (10.11 sanasi 2-chorakda)", Assert.Single(warnings));
        var t = Assert.Single(topics);
        Assert.Equal((2, 1), (t.Quarter!.Value, t.Week!.Value));
    }

    [Fact]
    public void Chorak_ajratuvchi_qatordan_kelib_sanaga_mos_kelmasa_ham_ogohlantirish()
    {
        var (topics, errors, warnings) = Run(Header, ["II chorak"], ["1", "", "", "20.10", "", "Ot", "1", "", ""]);
        Assert.Empty(errors);
        Assert.StartsWith("3-qator: chorak 2→1", Assert.Single(warnings));
        Assert.Equal(1, Assert.Single(topics).Quarter);
    }

    // ------------------------------------------------------------------ 2. hafta sanadan, chorak/hafta ixtiyoriy

    [Fact]
    public void Chorak_va_hafta_bo_sh_bo_lsa_sanadan_hisoblanadi_ogohlantirishsiz()
    {
        var (topics, errors, warnings) = Run(Header, ["1", "", "", "18.11", "", "Sifat", "1", "", ""]);
        Assert.Empty(errors);
        Assert.Empty(warnings);
        var t = Assert.Single(topics);
        Assert.Equal((2, 2, new DateOnly(2026, 11, 18)), (t.Quarter!.Value, t.Week!.Value, t.PlannedOn!.Value));
    }

    [Fact]
    public void Hafta_sanaga_mos_kelmasa_faqat_ogohlantirish()
    {
        var (topics, errors, warnings) = Run(Header, ["1", "2", "5", "18.11", "", "Sifat", "1", "", ""]);
        Assert.Empty(errors);
        Assert.Equal("2-qator: hafta 5→2 (18.11 sanasi 2-chorakning 2-haftasida)", Assert.Single(warnings));
        Assert.Equal(2, Assert.Single(topics).Week);
    }

    [Fact]
    public void Tushunarsiz_chorak_va_hafta_xato_emas_ogohlantirish()
    {
        var (parsed, parseErrors) = CurriculumService.ParseRows([Header, ["1", "beshinchi", "1-2", "10.11", "", "Ot", "1", "", ""], ["2", "7", "abc", "11.11", "", "Son", "1", "", ""]]);
        Assert.Empty(parseErrors);
        var (topics, errors, warnings) = CurriculumService.ResolveDates(parsed, Quarters, new Dictionary<DateOnly, string>());
        Assert.Empty(errors);
        Assert.Equal(2, topics.Count);
        Assert.All(topics, t => Assert.Equal(2, t.Quarter));
        Assert.Contains("2-qator: «Chorak» tushunarsiz (beshinchi) — sanadan aniqlanadi", warnings);
        Assert.Contains("3-qator: «Chorak» tushunarsiz (7) — sanadan aniqlanadi", warnings);
        Assert.Contains("3-qator: «Hafta» tushunarsiz (abc) — sanadan aniqlanadi", warnings);
    }

    [Fact]
    public void Ustoz_fayli_uchun_faqat_sana_majburiy()
    {
        var (parsed, _) = CurriculumService.ParseRows(
        [
            Header,
            ["1", "", "", "10.11", "", "Chorak va haftasiz", "1", "", ""],
            ["2", "2", "3", "", "", "Sanasiz", "1", "", ""],
        ]);
        Assert.Equal("3-qator (Sanasiz): «Sana» to'ldirilmagan", Assert.Single(CurriculumService.CompletenessErrors(parsed)));
    }

    [Fact]
    public void Mavzu_bo_sh_bo_lsa_xato_qoladi()
    {
        var (_, errors) = CurriculumService.ParseRows([Header, ["1", "2", "1", "10.11", "", "", "1", "", ""]]);
        Assert.Equal("2-qator: «Mavzu» bo'sh", Assert.Single(errors));
    }

    // ------------------------------------------------------------------ 3. ta'til va o'quv yilidan tashqari

    [Fact]
    public void Ta_til_kuni_ogohlantirish_eng_yaqin_chorakka_qo_shiladi()
    {
        // 07.11: 1-chorak 04.11 da tugagan (3 kun), 2-chorak 09.11 da boshlanadi (2 kun) → 2-chorak
        var (topics, errors, warnings) = Run(Header, ["1", "1", "", "07.11", "", "Ta'tildagi dars", "1", "", ""]);
        Assert.Empty(errors);
        Assert.Equal(["2-qator: 07.11 — ta'til kuni, 2-chorakka qo'shildi", "2-qator: chorak 1→2 (07.11 sanasi 2-chorakda)"], warnings);
        var t = Assert.Single(topics);
        Assert.Equal((2, 1, new DateOnly(2026, 11, 7)), (t.Quarter!.Value, t.Week!.Value, t.PlannedOn!.Value));

        // 05.11 — 1-chorakka yaqinroq; qish ta'tili 08.01 — 3-chorakka (12.01) yaqinroq
        (topics, errors, warnings) = Run(Header, ["1", "", "", "05.11", "", "A", "1", "", ""], ["2", "", "", "08.01", "", "B", "1", "", ""]);
        Assert.Empty(errors);
        Assert.Equal(2, warnings.Count);
        Assert.Equal([1, 3], topics.Select(x => x.Quarter!.Value));
        Assert.Equal(new DateOnly(2027, 1, 8), topics[1].PlannedOn);
    }

    [Theory]
    [InlineData("15.08", "15.08")]
    [InlineData("10.06", "10.06")]
    [InlineData("10.11.2025", "10.11")]
    [InlineData("28.08.2026", "28.08")]
    public void O_quv_yilidan_tashqaridagi_sana_xato_qoladi(string date, string shown)
    {
        var (parsed, _) = CurriculumService.ParseRows([Header, ["1", "", "", date, "", "Yozgi dars", "1", "", ""]]);
        var (topics, errors, _) = CurriculumService.ResolveDates(parsed, Quarters, new Dictionary<DateOnly, string>());
        Assert.Empty(topics);
        Assert.Equal($"2-qator: {shown} sanasi o'quv yilidan (02.09–25.05) tashqarida", Assert.Single(errors));
    }

    // ------------------------------------------------------------------ 4. sarlavha sinonimlari

    [Theory]
    [InlineData("№", "Topic", "Date", "Week", "Hours")]
    [InlineData("№ п/п", "Тема", "Дата", "Неделя", "Часы")]
    [InlineData("NO", "THEME", "DATE", "WEEK", "HOURS")]
    [InlineData("№", "MAVZU", "SANA", "HAFTA", "SOAT")]
    [InlineData("№", "Мавзу", "Сана", "Ҳафта", "Соат")]
    [InlineData("№ п/п", "Тема урока", "Дата проведения", "Неделя", "Кол-во часов")]
    public void Sarlavhalar_katta_kichik_harfsiz_va_sinonimlari_bilan_taniladi(string no, string topic, string date, string week, string hours)
    {
        var (topics, errors, warnings) = Run([no, topic, date, week, hours], ["1", "Ot", "10.11", "1", "2"]);
        Assert.Empty(errors);
        Assert.Empty(warnings);
        var t = Assert.Single(topics);
        Assert.Equal((1, "Ot", 2, 1, new DateOnly(2026, 11, 10)), (t.Order, t.Title, t.Hours, t.Week!.Value, t.PlannedOn!.Value));
    }

    [Fact]
    public void Haqiqiy_o_tilgan_sana_ustuni_reja_sanasi_emas()
    {
        var (topics, errors, _) = Run(["№", "Тема", "Дата", "Фактическая дата"], ["1", "Ot", "10.11", "12.11"]);
        Assert.Empty(errors);
        Assert.Equal(new DateOnly(2026, 11, 10), Assert.Single(topics).PlannedOn);
    }

    [Fact]
    public void Word_jadvali_ruscha_va_katta_harfli_sarlavha_bilan_o_qiladi()
    {
        using var ms = Docx(
            ["№ П/П", "ТЕМА", "ДАТА", "ЧАСЫ"],
            ["1", "Ot", "10.11", "1"],
            ["2", "Sifat", "18.11", "2"]);
        var (parsed, errors) = CurriculumService.Parse(ms, "reja.docx");
        Assert.Empty(errors);
        var (topics, dateErrors, warnings) = CurriculumService.ResolveDates(parsed, Quarters, new Dictionary<DateOnly, string>());
        Assert.Empty(dateErrors);
        Assert.Empty(warnings);
        Assert.Equal(["Ot", "Sifat"], topics.Select(t => t.Title));
        Assert.Equal([(2, 1), (2, 2)], topics.Select(t => (t.Quarter!.Value, t.Week!.Value)));
        Assert.Equal(2, topics[1].Hours);
    }

    [Fact]
    public void Word_jadvali_inglizcha_sarlavha_bilan_o_qiladi()
    {
        using var ms = Docx(["No", "Topic", "Date"], ["1", "Nouns", "10.11"]);
        var (parsed, errors) = CurriculumService.Parse(ms, "plan.docx");
        Assert.Empty(errors);
        Assert.Equal("Nouns", Assert.Single(parsed).Title);
    }

    // ------------------------------------------------------------------ 5. xato va ogohlantirish alohida

    [Fact]
    public void Xatolar_va_ogohlantirishlar_alohida_qaytadi()
    {
        var (parsed, _) = CurriculumService.ParseRows(
        [
            Header,
            ["1", "1", "1", "10.11", "", "Chorak noto'g'ri — ogohlantirish", "1", "", ""],
            ["2", "", "", "07.11", "", "Ta'til — ogohlantirish", "1", "", ""],
            ["3", "", "", "15.07", "", "Yozgi — xato", "1", "", ""],
        ]);
        var (topics, errors, warnings) = CurriculumService.ResolveDates(parsed, Quarters, new Dictionary<DateOnly, string>());
        Assert.Equal(["4-qator: 15.07 sanasi o'quv yilidan (02.09–25.05) tashqarida"], errors);
        Assert.Equal(["2-qator: chorak 1→2 (10.11 sanasi 2-chorakda)", "3-qator: 07.11 — ta'til kuni, 2-chorakka qo'shildi"], warnings);
        Assert.Equal(2, topics.Count);

        // faqat ogohlantirishlar — saqlashga to'sqinlik yo'q
        (topics, errors, warnings) = CurriculumService.ResolveDates(parsed.Take(2).ToList(), Quarters, new Dictionary<DateOnly, string>());
        Assert.Empty(errors);
        Assert.Equal(2, warnings.Count);
    }

    private static MemoryStream Docx(params string[][] rows)
    {
        var ms = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document))
        {
            var table = new Table(rows.Select(r => new TableRow(r.Select(c => new TableCell(new Paragraph(new Run(new Text(c))))))));
            doc.AddMainDocumentPart().Document = new Document(new Body(new Paragraph(new Run(new Text("Ish reja"))), table));
        }
        ms.Position = 0;
        return ms;
    }
}
