using System.Globalization;
using SchoolLms.Domain;

namespace SchoolLms.Application.Services;

/// <summary>
/// Which parents' message a certificate gets and its values (client, 2026-12-10):
/// an ordinary type → <see cref="AutoMessageKind.Certificate"/>; an olympiad type with a stage →
/// <see cref="AutoMessageKind.OlympiadStage"/>; without one → <see cref="AutoMessageKind.OlympiadOther"/>.
/// </summary>
public static class CertificateMessage
{
    public static (string Rule, Dictionary<string, string> Values, string? Error) Build(
        CertificateType type, Certificate cert, IReadOnlyList<string> subjectNames)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var fan = string.Join(", ", subjectNames);
        if (fan.Length == 0) return ("", values, "Fanni tanlang — xabarda «… fanidan» deb yoziladi.");
        values["{fan}"] = fan;

        if (!type.IsOlympiad)
        {
            var result = cert.Score is { } score ? score.ToString("0.##", CultureInfo.InvariantCulture) : cert.Level;
            values["{sertifikat}"] = string.IsNullOrWhiteSpace(result) ? type.Name : $"{type.Name} {result}";
            return (AutoMessageKind.Certificate, values, null);
        }

        if (cert.Place is not { } place) return ("", values, "Olimpiadada egallagan o'rinni kiriting.");
        values["{orin}"] = place.ToString(CultureInfo.InvariantCulture);
        if (cert.OlympiadStage is { } stage && OlympiadStages.Labels.TryGetValue(stage, out var label))
        {
            values["{bosqich}"] = label;
            return (AutoMessageKind.OlympiadStage, values, null);
        }
        values["{olimpiada}"] = string.IsNullOrWhiteSpace(cert.OlympiadName) ? type.Name : cert.OlympiadName!;
        return (AutoMessageKind.OlympiadOther, values, null);
    }
}
