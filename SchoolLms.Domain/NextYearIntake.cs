using System.Text.RegularExpressions;

namespace SchoolLms.Domain;

/// <summary>
/// Kelgusi yil 1-sinflari uchun joylar rejasi (docs/modules/next-year-intake.md). Qolgan sinflarning joyi
/// bugungi sinflardan hisoblanadi, 1-sinfga esa ko'tariladigan sinf yo'q — sonini maktab o'zi aytadi.
/// </summary>
public class FirstGradePlan
{
    /// <summary>O'quv yili, "2027-2028".</summary>
    public string Year { get; set; } = string.Empty;
    public int Seats { get; set; }
}

/// <summary>O'quv yili belgisi: doim "2027-2028" ko'rinishida.</summary>
public static partial class SchoolYears
{
    /// <summary>Sentabrdan yangi o'quv yili.</summary>
    private const int StartMonth = 9;

    /// <summary>
    /// Joriy o'quv yili. "Yangi o'quv yiliga o'tish" bosilgan bo'lsa — o'sha yozuv (sinflar aynan o'shanda
    /// ko'tariladi), hali bosilmagan bo'lsa — sana bo'yicha.
    /// </summary>
    public static string Current(string? stored, DateOnly today)
    {
        var m = Loose().Match(stored ?? "");
        if (m.Success && int.Parse(m.Groups[2].Value) == int.Parse(m.Groups[1].Value) + 1)
            return Label(int.Parse(m.Groups[1].Value));
        return Label(today.Month >= StartMonth ? today.Year : today.Year - 1);
    }

    public static string Next(string current) => Label(int.Parse(current[..4]) + 1);

    public static bool IsValid(string year) =>
        Strict().IsMatch(year) && int.Parse(year[5..]) == int.Parse(year[..4]) + 1;

    private static string Label(int start) => $"{start}-{start + 1}";

    [GeneratedRegex(@"^\s*([0-9]{4})\s*[-/–]\s*([0-9]{4})\s*$")]
    private static partial Regex Loose();

    [GeneratedRegex(@"\A[0-9]{4}-[0-9]{4}\z")]
    private static partial Regex Strict();
}
