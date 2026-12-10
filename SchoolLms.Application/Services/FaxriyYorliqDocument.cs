using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace SchoolLms.Application.Services;

/// <summary>
/// "Haftaning eng namunali o'quvchisi" Faxriy yorliq (client, 2026-12-10): the school's own blank
/// (faxriy_yorliq_A4.pdf, an A4 landscape picture — embedded as <c>Services/Assets/faxriy-yorliq.jpg</c>) with
/// the class before "-SINF O'QUVCHISI", the pupil's surname and name on the line before "GA HAFTA DAVOMIDA…"
/// and the date after "SANA:". Positions are in points on the 841.89 × 595.28 page, measured on the blank.
/// </summary>
public static class FaxriyYorliqDocument
{
    static FaxriyYorliqDocument() => QuestPDF.Settings.License = LicenseType.Community;

    private static readonly Color Navy = Color.FromHex("#0F1A3C");

    private static readonly Lazy<byte[]> Blank = new(() =>
    {
        using var stream = typeof(FaxriyYorliqDocument).Assembly.GetManifestResourceStream("SchoolLms.FaxriyYorliq.jpg")
            ?? throw new InvalidOperationException("Faxriy yorliq blankasi topilmadi");
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    });

    /// <summary>"Aliyev Ali Valiyevich" → "ALIYEV ALI": surname and name only (client: no patronymic).</summary>
    public static string NameOnBlank(string fullName)
    {
        var parts = Safe(fullName).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', parts.Take(2)).ToUpperInvariant();
    }

    /// <summary>"7-B" → "7-B" (a trailing "-sinf" is dropped — the blank prints it).</summary>
    public static string ClassOnBlank(string className)
    {
        var c = Safe(className).Trim();
        foreach (var tail in new[] { "-sinf", " sinf" })
            if (c.EndsWith(tail, StringComparison.OrdinalIgnoreCase)) c = c[..^tail.Length].Trim();
        return c.ToUpperInvariant();
    }

    /// <summary>The filled yorliq as a PNG (150 dpi, ~1750 × 1240 — good for a Telegram photo).</summary>
    public static byte[] Png(string fullName, string className, DateOnly date) =>
        Build(fullName, className, date)
            .GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = 150 }).First();

    private static Document Build(string fullName, string className, DateOnly date) => Document.Create(c => c.Page(page =>
    {
        page.Size(PageSizes.A4.Landscape());
        page.Margin(0);
        page.Background().Image(Blank.Value).FitArea();
        page.DefaultTextStyle(t => t.FontColor(Navy).Bold());
        page.Content().Layers(l =>
        {
            l.PrimaryLayer().Extend();
            Place(l.Layer(), 258, 260, 56, 20, t => t.ScaleToFit().Text(ClassOnBlank(className)).FontSize(14).ExtraBold());
            Place(l.Layer(), 114, 280, 352, 25, t => t.ScaleToFit().Text(NameOnBlank(fullName)).FontSize(19).ExtraBold());
            Place(l.Layer(), 494, 494, 100, 19, t => t.AlignLeft().Text(date.ToString("dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture)).FontSize(12).Bold(), center: false);
        });
    }));

    private static void Place(IContainer layer, float x, float y, float w, float h, Action<IContainer> content, bool center = true)
    {
        var box = layer.PaddingLeft(x).PaddingTop(y).Width(w).Height(h).AlignBottom();
        content(center ? box.AlignCenter() : box);
    }

    /// <summary>Uzbek ʻ/’ → the apostrophe every font has (as the olympiad certificate does).</summary>
    private static string Safe(string? s) =>
        (s ?? "").Replace('ʻ', '\'').Replace('ʼ', '\'').Replace('’', '\'').Replace('‘', '\'').Trim();
}
