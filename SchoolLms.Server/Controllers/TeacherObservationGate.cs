using System.Security.Claims;
using SchoolLms.Domain;

namespace SchoolLms.Server.Controllers;

/// <summary>
/// Who may read and write management observations (teacher-observations.md). The controller's
/// <c>[AdminPerm(..., GatedRead = true)]</c> is the door; this is the same rule for the places that
/// only need a yes/no — the audit log hides the rows without it.
/// </summary>
internal static class TeacherObservationGate
{
    private static bool IsAdmin(ClaimsPrincipal user) => user.IsInRole(Roles.Admin) || user.IsInRole(Roles.SuperAdmin);

    private static bool Has(ClaimsPrincipal user, string value) =>
        user.Claims.Any(c => c.Type == AdminPermAttribute.ClaimType && c.Value == value);

    /// <summary>Admin, superadmin, or staff with the key (full or view). Never a teacher account.</summary>
    public static bool CanRead(ClaimsPrincipal user) =>
        IsAdmin(user)
        || (user.IsInRole(Roles.Staff)
            && (Has(user, TeacherObservationAccess.PermissionKey)
                || Has(user, TeacherObservationAccess.PermissionKey + Roles.ViewSuffix)));

    /// <summary>Admin, superadmin, or staff with the full key.</summary>
    public static bool CanWrite(ClaimsPrincipal user) =>
        IsAdmin(user) || (user.IsInRole(Roles.Staff) && Has(user, TeacherObservationAccess.PermissionKey));

    /// <summary>May change or delete this row: its author, or an admin/superadmin (both need write).</summary>
    public static bool CanEdit(ClaimsPrincipal user, TeacherObservation row, string userId) =>
        CanWrite(user) && (IsAdmin(user) || row.CreatedBy == userId);
}

/// <summary>
/// Photos of observations — stored under <c>uploads/private/observations/</c> (the persistent
/// volume), which Program.cs never serves statically; read back only through the gated endpoint.
/// </summary>
internal static class TeacherObservationFiles
{
    public const long MaxBytes = 10_000_000;
    private const string Folder = "private/observations/";

    private static readonly Dictionary<string, string> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
        [".heic"] = "image/heic",
    };

    public static string? Validate(IFormFile? file)
    {
        if (file is null || file.Length == 0) return "Rasm bo'sh";
        if (file.Length > MaxBytes) return "Rasm 10 MB dan katta";
        return Types.ContainsKey(Path.GetExtension(file.FileName)) ? null : "Rasm JPG, PNG, WEBP yoki HEIC bo'lsin";
    }

    private static string Root(IWebHostEnvironment env) => Path.Combine(env.ContentRootPath, "uploads");

    public static async Task<string> SaveAsync(IWebHostEnvironment env, IFormFile file, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var relative = $"{Folder}{now:yyyy}/{now:MM}/{Guid.NewGuid():N}{Path.GetExtension(file.FileName).ToLowerInvariant()}";
        var full = Path.Combine(Root(env), relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await using var fs = File.Create(full);
        await file.CopyToAsync(fs, ct);
        return relative;
    }

    /// <summary>The file on disk — only for paths this class wrote.</summary>
    public static string? FullPath(IWebHostEnvironment env, string? relative)
    {
        if (relative is null || !relative.StartsWith(Folder, StringComparison.Ordinal) || relative.Contains("..", StringComparison.Ordinal))
            return null;
        var full = Path.Combine(Root(env), relative.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(full) ? full : null;
    }

    public static void Delete(IWebHostEnvironment env, string? relative)
    {
        if (FullPath(env, relative) is { } full) File.Delete(full);
    }

    public static string ContentType(string path) =>
        Types.TryGetValue(Path.GetExtension(path), out var type) ? type : "application/octet-stream";
}
