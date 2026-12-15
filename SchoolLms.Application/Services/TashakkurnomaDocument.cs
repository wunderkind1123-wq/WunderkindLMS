using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace SchoolLms.Application.Services;

/// <summary>
/// "Oyning eng namunali o'quvchisi" Tashakkurnoma (client, 2026-12-15): the school's own blank
/// (tashakkurnoma.png, 1280 × 904 — embedded as <c>Services/Assets/tashakkurnoma.png</c>) with the pupil's
/// surname and name on the line before "ga" and the date on the line above "Sana:". The blank has no place
/// for the class. Positions are in points on the 841.89 × 595.28 page, measured on the blank (× 0.658).
/// </summary>
public static class TashakkurnomaDocument
{
    static TashakkurnomaDocument() => QuestPDF.Settings.License = LicenseType.Community;

    /// <summary>The blank's own text colour.</summary>
    private static readonly Color Ink = Color.FromHex("#1C1C1C");

    private static readonly Lazy<byte[]> Blank = new(() =>
    {
        using var stream = typeof(TashakkurnomaDocument).Assembly.GetManifestResourceStream("SchoolLms.Tashakkurnoma.png")
            ?? throw new InvalidOperationException("Tashakkurnoma blankasi topilmadi");
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    });

    /// <summary>The filled tashakkurnoma as a PNG (150 dpi, ~1750 × 1240 — good for a Telegram photo).</summary>
    public static byte[] Png(string fullName, DateOnly date) =>
        Build(fullName, date)
            .GenerateImages(new ImageGenerationSettings { ImageFormat = ImageFormat.Png, RasterDpi = 150 }).First();

    private static Document Build(string fullName, DateOnly date) => Document.Create(c => c.Page(page =>
    {
        page.Size(PageSizes.A4.Landscape());
        page.Margin(0);
        page.Background().Image(Blank.Value).FitArea();
        page.DefaultTextStyle(t => t.FontColor(Ink).Bold());
        page.Content().Layers(l =>
        {
            l.PrimaryLayer().Extend();
            // Name line: 58–658 px, at y 604 px. Surname and name, as on the Faxriy yorliq.
            Place(l.Layer(), 40, 373, 392, 25,
                t => t.ScaleToFit().Text(FaxriyYorliqDocument.NameOnBlank(fullName)).FontSize(19).ExtraBold());
            // Date line: 58–224 px, at y 752 px.
            Place(l.Layer(), 38, 474, 109, 19,
                t => t.Text(date.ToString("dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture)).FontSize(12).Bold());
        });
    }));

    private static void Place(IContainer layer, float x, float y, float w, float h, Action<IContainer> content) =>
        content(layer.PaddingLeft(x).PaddingTop(y).Width(w).Height(h).AlignBottom().AlignCenter());
}
