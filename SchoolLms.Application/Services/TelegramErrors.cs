using System.Text.Json;

namespace SchoolLms.Application.Services;

/// <summary>
/// Why Telegram refused a message (client, 2026-12-11: "nega 3 taga yetmadi"). Every call of the "telegram"
/// HTTP client passes <see cref="TelegramErrorCapture"/>, which keeps Telegram's own <c>description</c> of a
/// refusal ("Forbidden: bot was blocked by the user"). A sender that writes a delivery log opens
/// <see cref="Watch"/> around its send and writes <see cref="Explain"/> of what it caught — in Uzbek.
/// </summary>
public static class TelegramErrors
{
    private sealed class Box
    {
        public string? Description;
    }

    private static readonly AsyncLocal<Box?> Current = new();

    /// <summary>Starts catching for the sends that follow (in this async flow) until disposed.</summary>
    public static Scope Watch() => new();

    public sealed class Scope : IDisposable
    {
        private readonly Box _box = new();
        private readonly Box? _previous;

        internal Scope()
        {
            _previous = Current.Value;
            Current.Value = _box;
        }

        /// <summary>Telegram's description of the last refusal since the scope began; null — none caught.</summary>
        public string? Description => _box.Description;

        /// <summary>The reason to write into a log row (Uzbek).</summary>
        public string Reason => Explain(_box.Description);

        public void Dispose() => Current.Value = _previous;
    }

    internal static void Note(string? description)
    {
        if (Current.Value is { } box && !string.IsNullOrWhiteSpace(description)) box.Description = description;
    }

    /// <summary>Telegram's description → a short Uzbek reason; unknown ones are kept after "Telegram rad etdi".</summary>
    public static string Explain(string? description)
    {
        var d = (description ?? "").Trim();
        if (d.Length == 0) return "Telegram xabarni qabul qilmadi";
        if (d.Contains("blocked by the user", StringComparison.OrdinalIgnoreCase)) return "Ota-ona botni bloklagan";
        if (d.Contains("user is deactivated", StringComparison.OrdinalIgnoreCase)) return "Telegram akkaunti o'chirilgan";
        if (d.Contains("chat not found", StringComparison.OrdinalIgnoreCase)) return "Chat topilmadi (bot bilan suhbat yo'q)";
        if (d.Contains("Too Many Requests", StringComparison.OrdinalIgnoreCase)) return "Telegram cheklovi (juda ko'p xabar) — keyinroq qayta urinadi";
        if (d.Contains("bot can't initiate", StringComparison.OrdinalIgnoreCase)) return "Ota-ona botda /start bosmagan";
        return $"Telegram rad etdi: {(d.Length > 200 ? d[..200] : d)}";
    }

    /// <summary>The <c>description</c> of a Telegram error body; null — not one.</summary>
    internal static string? DescriptionOf(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.TryGetProperty("description", out var d) ? d.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>On the "telegram" HTTP client: a refused call's description goes to <see cref="TelegramErrors"/>.</summary>
public sealed class TelegramErrorCapture : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var resp = await base.SendAsync(request, ct);
        if (!resp.IsSuccessStatusCode)
        {
            try
            {
                await resp.Content.LoadIntoBufferAsync(ct);   // the caller may still read the body
                TelegramErrors.Note(TelegramErrors.DescriptionOf(await resp.Content.ReadAsStringAsync(ct)));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // the reason is a nicety — never let it break a send
            }
        }
        return resp;
    }
}
