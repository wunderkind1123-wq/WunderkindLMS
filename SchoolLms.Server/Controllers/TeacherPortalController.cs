using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SchoolLms.Infrastructure.Data;
using SchoolLms.Application.Abstractions;
using SchoolLms.Application.Billing;
using SchoolLms.Application.Dtos;
using SchoolLms.Application.Hr;
using SchoolLms.Domain;
using SchoolLms.Application.Services;
using System.Security.Claims;

namespace SchoolLms.Server.Controllers;

/// <summary>
/// O'qituvchi ilovasi uchun API — faqat "teacher" roli (web admin'ga tegishli emas).
/// Har amal tokendagi foydalanuvchidan o'qituvchini aniqlaydi va faqat o'ziga tegishli
/// ma'lumotni ko'rsatadi/o'zgartiradi. Jurnalga yozish faqat o'qituvchining o'zi dars
/// beradigan sinf+fan uchun ruxsat etiladi (boshqasiga 403).
/// </summary>
[ApiController]
[Authorize(Roles = "teacher")]
[Route("api/teacher")]
public class TeacherPortalController(
    AppDbContext db, IWebHostEnvironment env, ReferenceCache refCache,
    TelegramService telegram) : ControllerBase
{
    /// <summary>Tokendagi foydalanuvchi id'si bo'yicha joriy o'qituvchini topadi.</summary>
    private async Task<Teacher?> Me()
    {
        var uid = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return uid is null ? null : await db.Teachers.FirstOrDefaultAsync(t => t.UserId == uid);
    }

    /// <summary>
    /// O'qituvchi shu EGADA (sinf yoki o'quv guruhi) shu fanni o'qitadimi?
    /// Qoida <see cref="TeacherOwnerAccess"/> da — uchala yuza (admin, o'qituvchi
    /// web, Telegram Mini App) uchun bitta manba (G-12).
    /// </summary>
    private Task<bool> Teaches(string teacherId, string classId, string subjectId) =>
        TeacherOwnerAccess.TeachesAsync(db, teacherId, classId, subjectId);

    /// <summary>
    /// O'qituvchi shu eganing O'QUVCHILARINI ko'ra oladimi: sinfda — rahbarlik
    /// yoki dars, guruhda — biriktirilganlik yoki dars.
    /// </summary>
    private Task<bool> TeachesClass(Teacher teacher, string classId) =>
        TeacherOwnerAccess.ReachesAsync(db, teacher, classId);

    // ---------- Profil ----------

    [HttpGet("me")]
    public async Task<ActionResult<TeacherProfileDto>> Profile()
    {
        var t = await Me();
        if (t is null) return NotFound();
        var user = t.UserId is null ? null : await db.Users.FindAsync(t.UserId);
        var names = (await db.Subjects.Where(s => t.SubjectIds.Contains(s.Id)).ToListAsync())
            .Select(s => new SubjectDto(s.Id, s.Name))
            .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var (roleName, rolePermissions) = await TeacherRoleAccess.OfAsync(db, user);
        return new TeacherProfileDto(t.Id, t.FullName, user?.Email ?? "", await HomeroomDirectory.LabelAsync(db, t.Id),
            names, t.Permissions, t.PhotoUrl, roleName, rolePermissions,
            await JournalSettingsGuard.TeachersMarkAttendanceAsync(db));
    }

    [HttpGet("meta")]
    public async Task<ActionResult<PortalMetaDto>> Meta() => await refCache.MetaAsync();

    /// <summary>Joriy maktab nomi — ilova brendingi/sarlavhasi uchun.</summary>
    [HttpGet("school")]
    public async Task<ActionResult<SchoolNameDto>> School()
    {
        var m = await db.SchoolMeta.FirstOrDefaultAsync();
        return new SchoolNameDto(m?.Name ?? "");
    }

    /// <summary>Bayram/dam olish kunlari — bu sanalarda dars bo'lmaydi (jadvalda "Bayram" deb ko'rsating).</summary>
    [HttpGet("holidays")]
    public async Task<ActionResult<IEnumerable<HolidayDto>>> Holidays() =>
        await db.Holidays.OrderBy(h => h.Date).Select(h => new HolidayDto(h.Date, h.Name)).ToListAsync();

    // ---------- Farzandni olib ketish (pickup) — sinf rahbari ----------

    private static PickupRequestDto PickupDto(PickupRequest p) =>
        new(p.Id, p.StudentId, p.StudentName, p.ClassName, p.Status, p.CreatedAt, p.AcceptedAt, p.AcceptedByName);

    /// <summary>Sinf rahbari sinfidagi pickup so'rovlari (kutilayotgan + so'nggilar).</summary>
    [HttpGet("pickups")]
    public async Task<ActionResult<IEnumerable<PickupRequestDto>>> Pickups()
    {
        var t = await Me();
        if (t is null) return NotFound();
        // Rahbarlik sinflari — bir nechta bo'lishi mumkin (2026-10-09).
        var classNames = await HomeroomDirectory.ClassNamesOfAsync(db, t.Id);
        if (classNames.Count == 0) return new List<PickupRequestDto>();
        // Faqat bugungi so'rovlar — har o'qish kuni mustaqil.
        var today = AppClock.Now.ToString("yyyy-MM-dd");
        var list = await db.PickupRequests
            .Where(p => classNames.Contains(p.ClassName) && p.CreatedAt.StartsWith(today))
            .OrderByDescending(p => p.CreatedAt).Take(50).ToListAsync();
        return list.Select(PickupDto).ToList();
    }

    /// <summary>
    /// Sinf rahbarligi bo'limi: shu rahbar sinfidagi o'quvchilar ro'yxati. Ota-onasi kelgan
    /// (pending pickup) o'quvchilar <c>hasPendingPickup=true</c> bilan belgilanadi.
    /// </summary>
    [HttpGet("homeroom")]
    public async Task<ActionResult<object>> Homeroom()
    {
        var t = await Me();
        if (t is null) return NotFound();
        // Bir nechta sinf bo'lsa — hammasining o'quvchilari, sinf tartibida (2026-10-09).
        var classes = await HomeroomDirectory.ClassesOfAsync(db, t.Id);
        if (classes.Count == 0)
            return Ok(new { className = "", students = new List<HomeroomStudentDto>() });
        var order = classes.Select((c, i) => (c.Name, i)).ToDictionary(x => x.Name, x => x.i, StringComparer.Ordinal);
        var classNames = order.Keys.ToList();

        var students = (await db.Students.Where(s => !s.IsArchived && classNames.Contains(s.ClassName))
                .ToListAsync())
            .OrderBy(s => order[s.ClassName]).ThenBy(s => s.FullName, StringComparer.Ordinal).ToList();
        var ids = students.Select(s => s.Id).ToList();
        // Pickup holati KUNLIK — faqat bugungi (o'qish kuni) so'rovlari; har kuni o'zi yangilanadi.
        var today = AppClock.Now.ToString("yyyy-MM-dd");
        var latest = (await db.PickupRequests
                .Where(p => ids.Contains(p.StudentId) && p.CreatedAt.StartsWith(today)).ToListAsync())
            .GroupBy(p => p.StudentId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.CreatedAt, StringComparer.Ordinal).First());

        var rows = students.Select(s =>
        {
            latest.TryGetValue(s.Id, out var pr);
            return new HomeroomStudentDto(s.Id, s.FullName, pr?.Status == "pending", pr?.Status, pr?.CreatedAt, s.ClassName);
        }).ToList();
        return Ok(new { className = string.Join(", ", classNames), students = rows });
    }

    /// <summary>
    /// Leaderboard sinf rahbari uchun (mijoz, 2026-11-27) — Mini App, FAQAT KO'RISH (ball qo'shish adminda qoladi).
    /// Doira: o'qituvchi rahbar bo'lgan sinflar (<c>class_homeroom_teachers</c>) va u "Sinf rahbari" qilib
    /// biriktirilgan yo'nalish guruhlari (<c>study_group_teachers</c>; jadval bo'yicha dars beradigan fan
    /// o'qituvchilari bu yerga KIRMAYDI). O'rin faqat sinf/guruh ichida — maktab bo'yicha o'rin berilmaydi
    /// (ota-onalardagi kabi). Har o'quvchining ballari qismlari bilan. Hisob — <see cref="LeaderboardService"/>.
    /// Rahbarligi yo'q o'qituvchiga bo'sh ro'yxat.
    /// </summary>
    [HttpGet("homeroom/leaderboard")]
    public async Task<IActionResult> HomeroomLeaderboard(CancellationToken ct)
    {
        var t = await Me();
        if (t is null) return NotFound();

        var classIds = (await HomeroomDirectory.ClassesOfAsync(db, t.Id, ct)).Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var trackIds = (await (from gt in db.StudyGroupTeachers.AsNoTracking()
                               join g in db.StudyGroups.AsNoTracking() on gt.GroupId equals g.Id
                               where gt.TeacherId == t.Id && g.IsTrack && !g.IsArchived
                               select g.Id).ToListAsync(ct))
            .Select(id => id.ToString()).ToHashSet(StringComparer.Ordinal);

        var result = await LeaderboardService.BuildAsync(db, AppClock.Today, ct);

        object Scope(string kind, LeaderboardScope s, IEnumerable<LeaderboardRow> rows)
        {
            var ranked = LeaderboardService.Rank(rows);
            return new
            {
                Kind = kind, s.Id, s.Name, Count = ranked.Count,
                Rows = ranked.Select(x => new
                {
                    x.Rank, x.Row.StudentId, x.Row.FullName, x.Row.ClassName,
                    x.Row.Grades, x.Row.GradeCount, x.Row.IsTrack, x.Row.Interim, x.Row.InterimCount,
                    x.Row.Attendance, x.Row.Lessons, x.Row.Absent, x.Row.MonthlyTest, x.Row.MonthlyCount,
                    x.Row.Behaviour, x.Row.ManualPoints, x.Row.Base, x.Row.Total, x.Row.IsNew, x.Row.DaysIn,
                }),
            };
        }

        var scopes = new List<object>();
        foreach (var c in result.Classes.Where(c => classIds.Contains(c.Id)))
            scopes.Add(Scope("class", c, result.Rows.Where(r => r.ClassId == c.Id)));
        foreach (var g in result.Tracks.Where(g => trackIds.Contains(g.Id)))
            scopes.Add(Scope("track", g, result.Rows.Where(r => r.TrackIds.Contains(g.Id))));

        return Ok(new
        {
            From = result.From.ToString("yyyy-MM-dd"),
            To = result.To.ToString("yyyy-MM-dd"),
            Weights = new
            {
                Grades = LeaderboardService.GradesWeight, Attendance = LeaderboardService.AttendanceWeight,
                Monthly = LeaderboardService.MonthlyWeight, Behaviour = LeaderboardService.BehaviourWeight,
            },
            Scopes = scopes,
        });
    }

    /// <summary>
    /// Sinf rahbarining o'quvchilari va kim qarzdorligi (mijoz, 2026-10-12; summasiz — 2026-10-30) — rahbarlikdagi sinflar va
    /// yo'nalish guruhlari. Faqat rahbarga: oddiy fan o'qituvchisi pulni ko'rmaydi (bo'sh ro'yxat).
    /// Mini App va web-portal ikkalasi shu endpointni o'qiydi. Batafsil: <c>HomeroomDebts.cs</c>.
    /// </summary>
    [HttpGet("homeroom/debts")]
    public async Task<ActionResult<HomeroomDebtsDto>> HomeroomDebtsList(CancellationToken ct)
    {
        var t = await Me();
        if (t is null) return NotFound();
        return await HomeroomDebts.ForTeacherAsync(db, t.Id, ct);
    }

    /// <summary>
    /// Qarz bo'yicha izohlar tarixi (mijoz, 2026-10-29: "sinf rahbari ota-ona bilan bog'lanib aniqlashtirib
    /// izoh yozishi kerak"). Admin'dagi "Moliya → Qarzdorlar → Izoh" bilan BITTA tarix (`debtor_actions`):
    /// rahbar admin yozganini, admin rahbar yozganini ko'radi. Faqat o'z o'quvchisi — boshqasi 404.
    /// </summary>
    [HttpGet("homeroom/debts/{studentId}/comments")]
    [BillingFault]
    public async Task<ActionResult<IEnumerable<SchoolLms.Application.Dtos.Billing.DebtorActionDto>>> HomeroomDebtComments(
        string studentId, CancellationToken ct = default)
    {
        var t = await Me();
        if (t is null || !await LeadsPupilAsync(t, studentId, ct)) return NotFound();
        return Ok(await new DebtorWorkflowService(db).ActionsAsync(studentId, ct));
    }

    /// <summary>
    /// Rahbar izoh yozadi: matn (majburiy) va ota-ona va'da bergan to'lov sanasi (ixtiyoriy, mijoz
    /// 2026-12-07; bugundan oldin — 400). Holat yo'q. Kim yozgani JWT'dan; bo'sh izoh — 400.
    /// O'chirish rahbarga berilmagan: tarixni admin boshqaradi.
    /// </summary>
    [HttpPost("homeroom/debts/{studentId}/comments")]
    [BillingFault]
    public async Task<ActionResult<SchoolLms.Application.Dtos.Billing.DebtorActionDto>> AddHomeroomDebtComment(
        string studentId, [FromBody] HomeroomDebtCommentRequest request, CancellationToken ct = default)
    {
        var t = await Me();
        if (t?.UserId is null || !await LeadsPupilAsync(t, studentId, ct)) return NotFound();
        BrokenPromiseScan.RejectPast(request.PromisedOn);
        return Ok(await new DebtorWorkflowService(db).AddActionAsync(
            studentId,
            new SchoolLms.Application.Dtos.Billing.CreateDebtorActionRequest(request.Comment, PromisedOn: request.PromisedOn),
            t.UserId, ct));
    }

    /// <summary>O'quvchi rahbarlikdagi sinf yoki yo'nalish guruhidami — qarzlar kartasi va qizil ro'yxat bilan bir doira.</summary>
    private async Task<bool> LeadsPupilAsync(Teacher t, string studentId, CancellationToken ct)
    {
        var (_, groupOf) = await new AttendanceRedListService(db, telegram).TeacherScopeAsync(t.Id, ct);
        return groupOf.ContainsKey(studentId);
    }

    public sealed record HomeroomDebtCommentRequest(string Comment, DateOnly? PromisedOn = null);

    /// <summary>
    /// Rahbarning ro'yxati Excel'da — ekrandagi filtr bilan: <paramref name="group"/> (sinf yoki guruh,
    /// bo'sh = hammasi) va <paramref name="all"/> (true = qarzi yo'qlar ham). Web-portal va brauzer uchun.
    /// </summary>
    [HttpGet("homeroom/debts/export")]
    public async Task<IActionResult> HomeroomDebtsExport(
        [FromQuery] string? group, [FromQuery] bool all = false, CancellationToken ct = default)
    {
        var t = await Me();
        if (t is null) return NotFound();
        var dto = await HomeroomDebts.ForTeacherAsync(db, t.Id, ct);
        return File(HomeroomDebts.Workbook(dto, group, all, t.FullName),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", HomeroomDebts.FileName(dto, group));
    }

    /// <summary>
    /// O'sha Excel — o'qituvchining o'z Telegram chatiga, bot hujjati bo'lib. Telegram ichida fayl yuklab
    /// olish ishonchsiz (Android jim e'tiborsiz qoldiradi), chatdagi faylni esa har telefon ochadi —
    /// ota-ona chekidagi bilan bir xil yo'l (TelegramReceiptController).
    /// 409 — Telegram ulanmagan; 503 — bot sozlanmagan; 502 — Telegram qabul qilmadi.
    /// </summary>
    [HttpPost("homeroom/debts/telegram")]
    [EnableRateLimiting("telegram")]
    public async Task<IActionResult> HomeroomDebtsToTelegram(
        [FromQuery] string? group, [FromQuery] bool all = false, CancellationToken ct = default)
    {
        var t = await Me();
        if (t is null) return NotFound();

        var chats = await PenaltyNotifier.RecipientsAsync(db, EmployeeKind.Teacher, t.Id, ct);
        if (chats.Count == 0)
            return Conflict(new
            {
                code = "telegram_not_linked",
                message = "Telegram hisobingiz ulanmagan. Ilovani Telegram ichidan oching.",
            });
        if (!telegram.IsConfigured)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                code = "telegram_not_configured",
                message = "Telegram bot sozlanmagan. Maktab ma'muriyatiga murojaat qiling.",
            });

        var dto = await HomeroomDebts.ForTeacherAsync(db, t.Id, ct);
        var bytes = HomeroomDebts.Workbook(dto, group, all, t.FullName);
        var rows = HomeroomDebts.Rows(dto, group, all);
        var caption = $"{(string.IsNullOrWhiteSpace(group) ? string.Join(", ", dto.Groups) : group)} — "
                      + $"{rows.Count(r => r.IsDebtor)} ta qarzdor";
        var delivered = false;
        foreach (var chat in chats)
            delivered |= await telegram.SendDocumentAsync(chat, bytes, HomeroomDebts.FileName(dto, group), caption, ct);

        return delivered
            ? Ok(new { sent = true })
            : StatusCode(StatusCodes.Status502BadGateway, new
            {
                code = "telegram_send_failed",
                message = "Telegram faylni qabul qilmadi. Botga /start yozib, qayta urinib ko'ring.",
            });
    }

    /// <summary>"Topshirish" — farzandni ota-onasiga topshiradi (sana qoldiradi) va ota-onaga push yuboradi.</summary>
    [HttpPost("homeroom/handover")]
    public async Task<ActionResult<PickupRequestDto>> Handover(HandoverRequest req)
    {
        var t = await Me();
        if (t is null) return NotFound();
        var s = await db.Students.FindAsync(req.StudentId);
        if (s is null || !(await HomeroomDirectory.ClassNamesOfAsync(db, t.Id)).Contains(s.ClassName)) return Forbid();

        var now = AppClock.Now.ToString("o");
        var today = AppClock.Now.ToString("yyyy-MM-dd");
        var pr = await db.PickupRequests.FirstOrDefaultAsync(
            p => p.StudentId == s.Id && p.Status == "pending" && p.CreatedAt.StartsWith(today));
        if (pr is null)
        {
            pr = new PickupRequest
            {
                StudentId = s.Id,
                StudentName = s.FullName,
                ClassName = s.ClassName,
                RequestedByUserId = s.UserId ?? "",
                Status = "accepted",
                CreatedAt = now,
            };
            db.PickupRequests.Add(pr);
        }
        else
        {
            pr.Status = "accepted";
        }
        pr.AcceptedAt = now;
        pr.AcceptedByTeacherId = t.Id;
        pr.AcceptedByName = t.FullName;
        await db.SaveChangesAsync();

        // Ota-onaga Telegram (push olib tashlandi, 2026-10-11).
        await PickupService.NotifyParentAsync(db, telegram, s.Id,
            $"✅ Farzandingiz topshirildi\n\n{s.FullName}ni olib ketishingiz mumkin — {t.FullName} topshirdi.");
        return PickupDto(pr);
    }

    /// <summary>"Qabul qildim" — so'rovni tasdiqlaydi va ota-onaga Telegram orqali ruxsat xabarini yuboradi.</summary>
    [HttpPost("pickups/{id}/accept")]
    public async Task<ActionResult<PickupRequestDto>> AcceptPickup(string id)
    {
        var t = await Me();
        if (t is null) return NotFound();
        var pr = await db.PickupRequests.FindAsync(id);
        if (pr is null) return NotFound();
        if (!(await HomeroomDirectory.ClassNamesOfAsync(db, t.Id)).Contains(pr.ClassName)) return Forbid();

        if (pr.Status != "accepted")
        {
            pr.Status = "accepted";
            pr.AcceptedAt = AppClock.Now.ToString("o");
            pr.AcceptedByTeacherId = t.Id;
            pr.AcceptedByName = t.FullName;
            await db.SaveChangesAsync();

            // Ota-onaga Telegram (push olib tashlandi, 2026-10-11).
            await PickupService.NotifyParentAsync(db, telegram, pr.StudentId,
                $"✅ Ruxsat berildi\n\n{pr.StudentName}ni olib ketishingiz mumkin — {t.FullName} qabul qildi.");
        }
        return PickupDto(pr);
    }

    // ---------- Dars beradigan sinflar va o'quv guruhlari ----------

    /// <summary>
    /// O'qituvchi yetadigan egalar: sinflar (rahbarlik yoki dars) va o'quv
    /// guruhlari (biriktirilganlik yoki dars). Guruhlar FAQAT cut-over
    /// o'chirgichi yoqilganda qo'shiladi — o'chiq bo'lsa ro'yxat bugungisi
    /// (G-12, §4.3).
    ///
    /// <para>
    /// Sinflar avvalgidek daraja+nom bo'yicha, guruhlar esa ularning
    /// ORTIDAN nomi bo'yicha keladi — eski mijoz kodi birinchi elementni
    /// olishda sinfni oladi.
    /// </para>
    /// </summary>
    [HttpGet("classes")]
    public async Task<ActionResult<IEnumerable<TeacherClassDto>>> Classes()
    {
        var t = await Me();
        if (t is null) return NotFound();

        var subjectNames = await db.Subjects.ToDictionaryAsync(s => s.Id, s => s.Name);
        var owners = await TeacherOwnerAccess.OwnersAsync(db, t);

        List<TeacherClassDto> Map(IEnumerable<TeacherOwner> source) =>
            [.. source.Select(o => new TeacherClassDto(
                o.Owner.Id, o.Owner.Name, 0, o.IsHomeroom,
                [.. o.SubjectIds
                    .Select(id => new SubjectDto(id, subjectNames.GetValueOrDefault(id, "")))
                    .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)],
                o.Owner.Kind))];

        var classGrades = await db.Classes.ToDictionaryAsync(c => c.Id, c => c.Grade);
        var classes = Map(owners.Where(o => o.Owner.IsClass))
            .Select(c => c with { Grade = classGrades.GetValueOrDefault(c.ClassId) })
            .OrderBy(c => c.Grade).ThenBy(c => c.ClassName).ToList();

        // Blok guruhi — "Ingliz tili, Katta (Fil+Ijt Ingliz)" (TZ 6.4).
        var labels = await BlockJournal.LabelsAsync(db);
        classes.AddRange(Map(owners.Where(o => o.Owner.IsGroup))
            .Select(c => labels.TryGetValue(c.ClassId, out var label) ? c with { ClassName = label } : c));
        return classes;
    }

    // ---------- O'quv guruhlari — "Guruhlarim" (X-3, students-parity.md §2.11) ----------
    //
    // RO'YXATNI KO'RISH — reach: guruhga BIRIKTIRILGAN (study_group_teachers) YOKI
    // jadvalda unda darsi bor o'qituvchi (xuddi /classes va guruh chatidagi kabi —
    // TeacherOwnerAccess.ReachesAsync, G-12).
    //
    // RO'YXATNI TAHRIRLASH — "when allowed" qoidasi: teacher-portal ruxsatlari
    // (TeacherPermissions) orasida guruh uchun alohida kalit yo'q, va study-group
    // modelida "kim tahrirlay oladi" degan qoida hali yozilmagan. ENG XAVFSIZ o'qish
    // tanlandi: FAQAT guruhga BIRIKTIRILGAN (study_group_teachers — "guruh o'qituvchisi",
    // ya'ni guruhni "yetakchi" bo'lgan) o'qituvchi qo'sha/chiqara oladi. Faqat jadvalda
    // darsi bor, biriktirilmagan o'qituvchi ro'yxatni FAQAT ko'radi — bu xuddi sinf
    // rahbarligi bilan darsning nomutanosibligiga o'xshaydi (TeacherOwnerAccess.cs fayl
    // boshidagi izoh: "GURUH EGASIDA SINF RAHBARI NIMA").

    /// <summary>O'qituvchining O'Z guruhlari — /classes bilan bir xil ega ro'yxatidan (G-12),
    /// lekin ro'yxat sahifasiga xos maydonlar (a'zolar soni, tahrirlash huquqi) bilan.</summary>
    [HttpGet("groups")]
    public async Task<ActionResult<IEnumerable<TeacherGroupDto>>> Groups()
    {
        var t = await Me();
        if (t is null) return NotFound();

        var owners = (await TeacherOwnerAccess.OwnersAsync(db, t)).Where(o => o.Owner.IsGroup).ToList();
        if (owners.Count == 0) return new List<TeacherGroupDto>();

        var groupIds = owners.Select(o => Guid.Parse(o.Owner.Id)).ToList();
        var groupsById = (await db.StudyGroups.AsNoTracking()
            .Where(g => groupIds.Contains(g.Id)).ToListAsync()).ToDictionary(g => g.Id);
        var subjectNames = await db.Subjects.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Name);
        var labels = await BlockJournal.LabelsAsync(db);

        var classRows = await db.StudyGroupClasses.AsNoTracking()
            .Where(c => groupIds.Contains(c.GroupId))
            .Join(db.Classes.AsNoTracking(), c => c.ClassId, cls => cls.Id,
                (c, cls) => new { c.GroupId, cls.Id, cls.Name, cls.Grade })
            .ToListAsync();
        var counts = await db.StudyGroupMembers.AsNoTracking()
            .Where(m => groupIds.Contains(m.GroupId) && m.LeftOn == null)
            .GroupBy(m => m.GroupId)
            .Select(g => new { GroupId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.GroupId, x => x.Count);

        return owners.Select(o =>
        {
            var id = Guid.Parse(o.Owner.Id);
            return new TeacherGroupDto(
                id, labels.GetValueOrDefault(o.Owner.Id, o.Owner.Name), o.Owner.SubjectId ?? "",
                subjectNames.GetValueOrDefault(o.Owner.SubjectId ?? "", ""),
                groupsById.GetValueOrDefault(id)?.Gender,
                [.. classRows.Where(c => c.GroupId == id).OrderBy(c => c.Grade).ThenBy(c => c.Name)
                    .Select(c => new StudyGroupClassRefDto(c.Id, c.Name, c.Grade))],
                counts.GetValueOrDefault(id),
                o.IsHomeroom); // guruh uchun IsHomeroom == biriktirilgan ("yetakchi")
        })
        .OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
        .ToList();
    }

    /// <summary>Guruh ro'yxati (FAOL a'zolar) — o'qituvchi guruhga YETSA ko'radi,
    /// tahrirlash huquqidan qat'i nazar (biriktirilgan yoki jadvalda darsi bor).</summary>
    [HttpGet("groups/{id:guid}/members")]
    public async Task<ActionResult<IEnumerable<StudyGroupMemberDto>>> GroupMembers(Guid id)
    {
        var (t, group, reaches, _) = await GroupAccessAsync(id);
        if (t is null) return NotFound();
        if (group is null || !reaches) return Forbid();

        return await GroupMembersAsync(group.Id);
    }

    /// <summary>Ro'yxatga qo'shish mumkin bo'lgan nomzodlar (guruh boqadigan sinflardan,
    /// jins va fan mosligi tekshirilib) — FAQAT guruhga biriktirilgan o'qituvchiga.</summary>
    [HttpGet("groups/{id:guid}/candidates")]
    public async Task<ActionResult<IEnumerable<GroupCandidateDto>>> GroupCandidates(Guid id)
    {
        var (t, group, _, canEdit) = await GroupAccessAsync(id);
        if (t is null) return NotFound();
        if (group is null || !canEdit) return Forbid();

        var feedingClassIds = await db.StudyGroupClasses
            .Where(c => c.GroupId == id).Select(c => c.ClassId).ToListAsync();
        return await new StudyGroupService(db)
            .CandidatesAsync(feedingClassIds, group.Gender, group.SubjectId, excludeGroupId: id, track: group.IsTrack);
    }

    /// <summary>Guruhga bir yoki bir nechta o'quvchi qo'shadi — FAQAT biriktirilgan o'qituvchiga.
    /// Tekshiruvlar (boquvchi sinf, jins, "bitta fandan bitta guruh") — StudyGroupService'da.</summary>
    [HttpPost("groups/{id:guid}/members")]
    public async Task<IActionResult> AddGroupMembers(Guid id, AddGroupMembersRequest req)
    {
        var (t, group, _, canEdit) = await GroupAccessAsync(id);
        if (t is null) return NotFound();
        if (group is null || !canEdit) return Forbid();

        var uid = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var error = await new StudyGroupService(db).AddMembersAsync(group, req.StudentIds ?? [], uid);
        if (error is not null) return BadRequest(new { message = error });

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (StudyGroupService.IsOneGroupPerSubjectViolation(ex))
        {
            return Conflict(new { message = StudyGroupService.OneGroupPerSubjectMessage });
        }
        return NoContent();
    }

    /// <summary>O'quvchini guruhdan chiqarish — a'zolik SABAB bilan yopiladi, o'chirilmaydi.
    /// FAQAT biriktirilgan o'qituvchiga.</summary>
    [HttpPost("groups/{id:guid}/members/{memberId:guid}/remove")]
    public async Task<IActionResult> RemoveGroupMember(Guid id, Guid memberId, RemoveGroupMemberRequest? req)
    {
        var (t, group, _, canEdit) = await GroupAccessAsync(id);
        if (t is null) return NotFound();
        if (group is null || !canEdit) return Forbid();

        var member = await db.StudyGroupMembers
            .FirstOrDefaultAsync(m => m.Id == memberId && m.GroupId == id);
        if (member is null) return NotFound();
        if (member.LeftOn is not null) return BadRequest(new { message = "Bu a'zolik allaqachon yopilgan" });

        StudyGroupService.CloseMember(member, req?.Reason);
        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>
    /// X-3 ruxsat darvozasi: guruh (topilsa), reach (ko'rish — biriktirilgan YOKI
    /// jadvalda darsi bor) va tahrirlash huquqi (FAQAT biriktirilgan). Tokendagi
    /// foydalanuvchidan aniqlangan o'qituvchidan boshqasi hech qachon ishlatilmaydi —
    /// so'rovdan teacherId QABUL QILINMAYDI.
    /// </summary>
    private async Task<(Teacher? Teacher, StudyGroup? Group, bool Reaches, bool CanEdit)> GroupAccessAsync(Guid id)
    {
        var t = await Me();
        if (t is null) return (null, null, false, false);

        var group = await db.StudyGroups.FirstOrDefaultAsync(g => g.Id == id);
        if (group is null) return (t, null, false, false);

        var reaches = await TeacherOwnerAccess.ReachesAsync(db, t, id.ToString());
        var canEdit = reaches && await db.StudyGroupTeachers
            .AnyAsync(x => x.GroupId == id && x.TeacherId == t.Id);
        return (t, group, reaches, canEdit);
    }

    /// <summary>Guruh a'zolari (FAOL) — StudyGroupsController.MembersAsync bilan bir xil shakl,
    /// lekin bu yerda tarix (LeftOn != null) qaytarilmaydi: o'qituvchi ekrani faqat bugungi
    /// ro'yxatni ko'rsatadi.</summary>
    private async Task<List<StudyGroupMemberDto>> GroupMembersAsync(Guid groupId)
    {
        var rows = await db.StudyGroupMembers.AsNoTracking()
            .Where(m => m.GroupId == groupId && m.LeftOn == null)
            .Join(db.Students.AsNoTracking(), m => m.StudentId, s => s.Id, (m, s) => new
            {
                m.Id, m.StudentId, s.FullName, s.ClassName, s.Gender,
                m.JoinedOn, m.LeftOn, m.LeaveReason,
            })
            .ToListAsync();

        return [.. rows
            .OrderBy(r => r.FullName, StringComparer.OrdinalIgnoreCase)
            .Select(r => new StudyGroupMemberDto(
                r.Id, r.StudentId, r.FullName, r.ClassName, r.Gender,
                r.JoinedOn, r.LeftOn, r.LeaveReason))];
    }

    // ---------- Jadval ----------

    [HttpGet("schedule")]
    public async Task<ActionResult<IEnumerable<TeacherLessonDto>>> Schedule(
        [FromQuery] int? quarter, [FromQuery] int? week)
    {
        var t = await Me();
        if (t is null) return NotFound();
        if (!t.Permissions.Contains(TeacherPermissions.Schedule)) return Forbid();

        var (curQ, curW) = await PortalSchedule.CurrentQuarterWeekAsync(db);
        // Yig'ish mantig'i `PortalSchedule.TeacherWeekAsync` da — Telegram Mini App
        // ning "bugungi darslar" ekrani ham aynan shu yerdan oladi.
        return await PortalSchedule.TeacherWeekAsync(db, t.Id, quarter ?? curQ, week ?? curW);
    }

    // ---------- Maosh — o'qituvchiga KO'RSATILMAYDI ----------
    //
    // Client, 2026-09-28: "o'qituvchilar accountida o'zining oylik maoshi ko'rinmasin". A hard
    // rule, not the per-teacher `salary` key any more: every teacher client (Mini App, PWA, web)
    // read its salary here, so closing it here closes it everywhere — an old cached client gets
    // a readable 403 instead of the numbers. The admin ledger is untouched.
    [HttpGet("salary")]
    public ActionResult Salary() =>
        StatusCode(StatusCodes.Status403Forbidden, new { message = "Maosh ma'lumoti o'qituvchi hisobida ko'rsatilmaydi." });

    // ---------- Jarimalar — o'qituvchining o'zi ko'radi ----------
    //
    // Client, 2026-10-07: "qo'yilgan jarima ustozga shaxsiy kabinetida ko'rinishi". Only the
    // teacher's own fines, cancelled ones marked; no salary figure leaks through here.

    /// <summary>The signed-in teacher's own fines, newest first.</summary>
    [HttpGet("penalties")]
    public async Task<ActionResult<IEnumerable<EmployeePenaltyDto>>> Penalties(CancellationToken ct)
    {
        var t = await Me();
        if (t is null) return NotFound();
        return Ok(await new PayrollAdjustmentService(db).PenaltiesForTeacherAsync(t.Id, ct));
    }

    // ---------- Jurnal (faqat o'zi dars beradigan sinf+fan) ----------

    /// <summary>
    /// Eganing jurnal ro'yxati — <see cref="LessonRoster"/> dan (G-5/G-12).
    ///
    /// <para>
    /// <b>Faqat faol o'quvchilar</b> (mijoz, 2026-09-29): arxivdagilar jurnalda ham, davomatda
    /// ham ko'rinmaydi — arxivlanganda ular sinfdan chiqariladi (StudentArchiveService).
    /// </para>
    /// </summary>
    [HttpGet("journal/students")]
    public async Task<ActionResult<IEnumerable<StudentDto>>> JournalStudents([FromQuery] string classId)
    {
        var t = await Me();
        if (t is null) return NotFound();
        // O'rindosh ustoz (2026-10-07): the class of a lesson they cover.
        if (!t.Permissions.Contains(TeacherPermissions.Journal)
            || (!await TeachesClass(t, classId) && !await LessonSubstitutionService.CoversClassAsync(db, t.Id, classId)))
            return Forbid();

        var owner = await LessonRoster.OwnerAsync(db, classId);
        if (owner is null) return NotFound();
        var students = await LessonRoster.ForLessonAsync(db, owner);
        // Blok guruhida o'quvchi yonida manba sinfi ("Ali V. · Filologiya", TZ 6.4) — ClassName o'rnida.
        var sources = await BlockJournal.SourceNamesAsync(db, classId);

        // O'qituvchi jurnalida pul KO'RSATILMAYDI: `Balance` null qoladi
        // (P1-21, SPEC §4.3 — o'quvchining qarzi o'qituvchining ishi emas).
        return students.Select(s => new StudentDto(
                s.Id, s.FullName, s.BirthDate, s.Address, s.Gender,
                s.ParentFullName, s.ParentPhone, sources.GetValueOrDefault(s.Id, s.ClassName), s.EnrollmentDate, null,
                s.SubGroup,
                s.LastName, s.FirstName, s.MiddleName, s.BirthCertificateUrl,
                s.ParentLastName, s.ParentFirstName, s.ParentMiddleName, s.ParentPassportUrl,
                s.IsArchived, s.ArchivedAt, s.ArchiveReason))
            .ToList();
    }

    [HttpGet("journal/columns")]
    public async Task<ActionResult<IEnumerable<JournalColumnDto>>> Columns(
        [FromQuery] string classId, [FromQuery] string subjectId, [FromQuery] int quarter)
    {
        if (!await Authorized(classId, subjectId)) return Forbid();
        return await JournalService.ComputeColumnsAsync(db, classId, subjectId, quarter);
    }

    [HttpGet("journal")]
    public async Task<ActionResult<IEnumerable<JournalEntryDto>>> Entries(
        [FromQuery] string classId, [FromQuery] string subjectId, [FromQuery] int quarter)
    {
        if (!await Authorized(classId, subjectId)) return Forbid();
        return await JournalService.GetEntriesAsync(db, classId, subjectId, quarter);
    }

    [HttpPut("journal")]
    public async Task<IActionResult> SetEntry(SetJournalEntryRequest req)
    {
        if (!await Authorized(req.ClassId, req.SubjectId, req.Date)) return Forbid();
        // Hali o'tilmagan (sanasi kelmagan) darsga baho/jurnal kiritib bo'lmaydi.
        if (string.CompareOrdinal(req.Date, AppClock.Now.ToString("yyyy-MM-dd")) > 0)
            return BadRequest(new { message = "Dars hali o'tilmagan — kelajakdagi sanaga baho qo'yib bo'lmaydi" });
        // Teachers no longer mark attendance unless the school turns it back on (client, 2026-10-15):
        // the nurse's reason stays whatever this request carries — never a 400, the grade and
        // homework of the same request still go in.
        var keepReason = !await JournalSettingsGuard.TeachersMarkAttendanceAsync(db);
        var error = await JournalService.SetEntryAsync(db, req, keepReason);
        if (error is not null) return BadRequest(new { message = error });
        return NoContent();
    }

    [HttpDelete("journal")]
    public async Task<IActionResult> ClearEntry(
        [FromQuery] string classId, [FromQuery] string subjectId, [FromQuery] int quarter,
        [FromQuery] string studentId, [FromQuery] string date, [FromQuery] int period)
    {
        if (!await Authorized(classId, subjectId, date)) return Forbid();
        // Same rule as the write: a row with the nurse's reason survives a teacher's clear.
        var keepReason = !await JournalSettingsGuard.TeachersMarkAttendanceAsync(db);
        await JournalService.ClearEntryAsync(db, classId, subjectId, quarter, studentId, date, period, keepReason);
        return NoContent();
    }

    [HttpGet("journal/notes")]
    public async Task<ActionResult<IEnumerable<JournalTopicDto>>> Notes(
        [FromQuery] string classId, [FromQuery] string subjectId, [FromQuery] int quarter)
    {
        if (!await Authorized(classId, subjectId)) return Forbid();
        return await JournalService.GetNotesAsync(db, classId, subjectId, quarter);
    }

    [HttpPut("journal/notes")]
    public async Task<IActionResult> SetNote(SetLessonNoteRequest req)
    {
        if (!await Authorized(req.ClassId, req.SubjectId, req.Date)) return Forbid();
        var error = await JournalService.SetNoteAsync(db, req);
        if (error is not null) return BadRequest(new { message = error });
        return NoContent();
    }

    // ---------- Uy vazifasi bajarilishi (docs/modules/homework-completion.md) ----------
    //
    // Same table as the admin's, behind the journal's own gate: the `journal` key and a lesson of this
    // subject in this class/group on the timetable (or a covered lesson — the substitute's rule).

    /// <summary>Pupil × lesson homework statuses of the teacher's own class/group + subject.</summary>
    [HttpGet("journal/homework")]
    public async Task<ActionResult<HomeworkSheetDto>> HomeworkSheet(
        [FromQuery] string ownerId, [FromQuery] string subjectId, [FromQuery] string? from,
        [FromQuery] string? to, [FromQuery] string? ownerKind, CancellationToken ct = default)
    {
        if (!await Authorized(ownerId, subjectId)) return Forbid();
        var owner = await HomeworkCompletionService.OwnerAsync(db, ownerKind, ownerId, ct);
        if (owner is null) return NotFound(new { message = HomeworkCompletionService.OwnerNotFoundMessage });
        var error = HomeworkCompletionService.ParseRange(from, to, out var start, out var end);
        if (error is not null) return BadRequest(new { message = error });
        return await HomeworkCompletionService.BuildSheetAsync(db, owner, subjectId, start, end, ct);
    }

    /// <summary>The same table as .xlsx.</summary>
    [HttpGet("journal/homework/export")]
    public async Task<IActionResult> HomeworkExport(
        [FromQuery] string ownerId, [FromQuery] string subjectId, [FromQuery] string? from,
        [FromQuery] string? to, [FromQuery] string? ownerKind, CancellationToken ct = default)
    {
        if (!await Authorized(ownerId, subjectId)) return Forbid();
        var owner = await HomeworkCompletionService.OwnerAsync(db, ownerKind, ownerId, ct);
        if (owner is null) return NotFound(new { message = HomeworkCompletionService.OwnerNotFoundMessage });
        var error = HomeworkCompletionService.ParseRange(from, to, out var start, out var end);
        if (error is not null) return BadRequest(new { message = error });
        var sheet = await HomeworkCompletionService.BuildSheetAsync(db, owner, subjectId, start, end, ct);
        return File(HomeworkCompletionService.ExportXlsx(sheet),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"uy-vazifasi_{sheet.From}_{sheet.To}.xlsx");
    }

    /// <summary>
    /// Bulk write of homework statuses. Every date must be one the teacher may write (own lesson, or a
    /// covered lesson on that date) and not in the future — the rules of <c>PUT journal</c>.
    /// </summary>
    [HttpPut("journal/homework")]
    public async Task<IActionResult> SaveHomework(SaveHomeworkMarksRequest req, CancellationToken ct = default)
    {
        var dates = (req.Marks ?? []).Select(m => m.Date).Distinct(StringComparer.Ordinal).ToList();
        if (!await AuthorizedOnDates(req.OwnerId, req.SubjectId, dates)) return Forbid();
        var today = AppClock.Now.ToString("yyyy-MM-dd");
        if (dates.Any(d => string.CompareOrdinal(d, today) > 0))
            return BadRequest(new { message = HomeworkCompletionService.FutureDateMessage });
        var owner = await HomeworkCompletionService.OwnerAsync(db, req.OwnerKind, req.OwnerId, ct);
        if (owner is null) return NotFound(new { message = HomeworkCompletionService.OwnerNotFoundMessage });
        var error = await HomeworkCompletionService.SaveAsync(db, owner, req.SubjectId, req.Marks, ct);
        if (error is not null) return BadRequest(new { message = error });
        return NoContent();
    }

    /// <summary>Mavzular shabloni (.xlsx) — o'qituvchi o'z sinf+fani uchun jadval kunlari bilan.</summary>
    [HttpGet("journal/topics-template")]
    public async Task<IActionResult> TopicsTemplate(
        [FromQuery] string classId, [FromQuery] string subjectId, [FromQuery] int quarter)
    {
        if (!await Authorized(classId, subjectId)) return Forbid();
        var bytes = await JournalService.TopicTemplateXlsxAsync(db, classId, subjectId, quarter);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "mavzular_shablon.xlsx");
    }

    /// <summary>To'ldirilgan Excel'dan mavzu+uy vazifani import (darsni "o'tilgan" qilmaydi).</summary>
    [HttpPost("journal/topics-import")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<TopicImportResultDto>> TopicsImport(
        [FromForm] string classId, [FromForm] string subjectId, [FromForm] int quarter, IFormFile? file)
    {
        if (!await Authorized(classId, subjectId)) return Forbid();
        if (file is null || file.Length == 0)
            return BadRequest(new { message = "Fayl tanlanmagan" });
        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Faqat .xlsx (Excel) fayl qabul qilinadi" });

        List<string[]> rows;
        try
        {
            await using var stream = file.OpenReadStream();
            rows = ExcelImport.ReadRows(stream, JournalService.TopicHeaders.Length);
        }
        catch
        {
            return BadRequest(new { message = "Faylni o'qib bo'lmadi — buzilmagan .xlsx ekanini tekshiring" });
        }

        return await JournalService.ImportTopicsAsync(db, classId, subjectId, quarter, rows);
    }

    [HttpGet("journal/quarter-grades")]
    public async Task<ActionResult<IEnumerable<QuarterGradeRowDto>>> QuarterGrades(
        [FromQuery] string classId, [FromQuery] string subjectId, [FromQuery] int quarter)
    {
        if (!await Authorized(classId, subjectId)) return Forbid();
        return await JournalService.GetQuarterGradesAsync(db, classId, subjectId, quarter);
    }

    [HttpPut("journal/quarter-grades")]
    public async Task<IActionResult> SetQuarterGrade(SetQuarterGradeRequest req)
    {
        if (!await Authorized(req.ClassId, req.SubjectId)) return Forbid();
        // Chorak bahosini kiritish FAQAT admin ochgan chorak uchun ruxsat etiladi.
        var q = await db.Quarters.FirstOrDefaultAsync(x => x.Quarter == req.Quarter);
        if (q is null || !q.GradesOpen)
            return StatusCode(403, new { message = "Bu chorak uchun baho kiritish yopiq — administrator ochishi kerak." });
        if (await JournalService.SetQuarterGradeAsync(db, req) is { } error) return BadRequest(new { message = error });
        return NoContent();
    }

    // ---------- O'quvchilarni baholash (fan o'qituvchisi o'z fanidan) ----------

    /// <summary>Baholash turlari (admin belgilaydi; o'qituvchi shular bo'yicha o'z fanidan baho qo'yadi).</summary>
    [HttpGet("evaluation/types")]
    public async Task<ActionResult<IEnumerable<EvaluationTypeDto>>> EvalTypes() =>
        await db.EvaluationTypes.OrderBy(t => t.CreatedAt)
            .Select(t => new EvaluationTypeDto(t.Id, t.Name, t.Description)).ToListAsync();

    /// <summary>
    /// O'qituvchining shu sinf+fan bo'yicha baholash jadvali (tanlangan oy): o'quvchilar × baholash
    /// turlari bo'yicha 1-5 baho. Faqat o'qituvchi shu sinfda shu fanni o'qitsa (aks holda 403).
    /// </summary>
    [HttpGet("evaluation/board")]
    public async Task<ActionResult<EvaluationBoardDto>> EvalBoard(
        [FromQuery] string classId, [FromQuery] string subjectId, [FromQuery] string? month)
    {
        var t = await Me();
        if (t is null) return NotFound();
        if (!await Teaches(t.Id, classId, subjectId)) return Forbid();
        var owner = await LessonRoster.OwnerAsync(db, classId);
        if (owner is null) return NotFound();

        var current = AppClock.Now.ToString("yyyy-MM");
        var gradeMonths = await db.EvaluationGrades
            .Where(g => g.SubjectId == subjectId && g.Month.Length >= 7)
            .Select(g => g.Month).Distinct().ToListAsync();
        var months = gradeMonths.Append(current).Distinct()
            .OrderByDescending(x => x, StringComparer.Ordinal).ToList();
        if (string.IsNullOrEmpty(month) || month.Length < 7 || !months.Contains(month))
            month = months.FirstOrDefault() ?? current;

        var types = await db.EvaluationTypes.OrderBy(x => x.CreatedAt)
            .Select(x => new EvaluationTypeDto(x.Id, x.Name, x.Description)).ToListAsync();
        // Ro'yxat — egadan (G-5): sinfda bugungi so'rovning aynan o'zi, guruhda faol a'zolar.
        var students = (await LessonRoster.ForLessonAsync(db, owner))
            .Select(s => new { s.Id, s.FullName, s.ClassName }).ToList();
        var gradesByStudent = (await db.EvaluationGrades
                .Where(g => g.SubjectId == subjectId && g.Month == month).ToListAsync())
            .GroupBy(g => g.StudentId).ToDictionary(g => g.Key, g => g.ToList());

        var rows = students.Select(s =>
        {
            var dict = (gradesByStudent.GetValueOrDefault(s.Id) ?? [])
                .GroupBy(g => g.EvaluationTypeId).ToDictionary(g => g.Key, g => g.First().Score);
            var avg = dict.Count > 0 ? Math.Round(dict.Values.Average(), 1) : 0;
            return new EvaluationRowDto(s.Id, s.FullName, s.ClassName, 0, 0,
                Array.Empty<AttendanceReasonCountDto>(), dict, avg);
        }).ToList();

        return new EvaluationBoardDto(months, month, 0, types, rows, subjectId, Array.Empty<SubjectDto>());
    }

    /// <summary>
    /// O'qituvchi o'z fanidan bitta o'quvchiga bitta tur bo'yicha bir oyda baho qo'yadi (1-5).
    /// Score bo'sh/1-5 dan tashqari = o'sha bahoni tozalash. So'rovda <c>ClassId</c> va <c>SubjectId</c>
    /// majburiy (egalik tekshiruvi); o'quvchi shu sinfga tegishli bo'lishi shart.
    /// </summary>
    [HttpPost("evaluation/grade")]
    public async Task<IActionResult> EvalGrade(SetEvaluationGradeRequest req)
    {
        var t = await Me();
        if (t is null) return NotFound();
        if (string.IsNullOrWhiteSpace(req.ClassId) || string.IsNullOrWhiteSpace(req.SubjectId))
            return BadRequest(new { message = "Sinf va fan ko'rsatilishi shart" });
        if (string.IsNullOrEmpty(req.Month) || req.Month.Length < 7)
            return BadRequest(new { message = "Oy tanlanmagan" });
        if (!await Teaches(t.Id, req.ClassId!, req.SubjectId!)) return Forbid();

        // O'quvchi shu EGAning ro'yxatida bo'lishi shart — sinfda sinf nomi bo'yicha
        // (bugungi qoida), guruhda esa faol a'zolik bo'yicha.
        var owner = await LessonRoster.OwnerAsync(db, req.ClassId!);
        var student = await db.Students.FindAsync(req.StudentId);
        if (owner is null || student is null
            || !(await LessonRoster.ForLessonAsync(db, owner))
                .Any(s => s.Id == student.Id))
            return BadRequest(new
            {
                message = owner?.IsGroup == true
                    ? "O'quvchi bu guruhga tegishli emas"
                    : "O'quvchi bu sinfga tegishli emas",
            });

        var subj = req.SubjectId!;
        var existing = await db.EvaluationGrades.FirstOrDefaultAsync(g =>
            g.StudentId == req.StudentId && g.EvaluationTypeId == req.TypeId
            && g.Month == req.Month && g.SubjectId == subj);

        if (req.Score is null or < 1 or > 5)
        {
            if (existing is not null) db.EvaluationGrades.Remove(existing);
        }
        else if (existing is null)
        {
            db.EvaluationGrades.Add(new EvaluationGrade
            {
                StudentId = req.StudentId,
                EvaluationTypeId = req.TypeId,
                SubjectId = subj,
                Month = req.Month,
                Week = req.Week,
                Score = req.Score.Value,
                UpdatedAt = AppClock.Now.ToString("o"),
            });
        }
        else
        {
            existing.Score = req.Score.Value;
            existing.Week = req.Week;
            existing.UpdatedAt = AppClock.Now.ToString("o");
        }
        await db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Joriy o'qituvchida shu bo'limga (perm) ruxsat bormi.</summary>
    private async Task<bool> HasPerm(string perm)
    {
        var t = await Me();
        return t is not null && t.Permissions.Contains(perm);
    }

    /// <summary>Jurnal ruxsati + shu sinf+fanga dars beradimi.</summary>
    /// <param name="date">A write's lesson date — a substitute writes only on the day they cover.</param>
    private async Task<bool> Authorized(string classId, string subjectId, string? date = null)
    {
        var t = await Me();
        if (t is null || !t.Permissions.Contains(TeacherPermissions.Journal)) return false;
        if (await Teaches(t.Id, classId, subjectId)) return true;
        // O'rindosh ustoz (2026-10-07): the class+subject of a lesson they cover.
        return await LessonSubstitutionService.CoversAsync(db, t.Id, classId, subjectId, date);
    }

    /// <summary>
    /// <see cref="Authorized"/> for a write spanning several dates: the teacher of the subject may write
    /// any of them; a substitute only the dates they cover. No dates — the plain read rule.
    /// </summary>
    private async Task<bool> AuthorizedOnDates(string classId, string subjectId, IReadOnlyCollection<string> dates)
    {
        var t = await Me();
        if (t is null || !t.Permissions.Contains(TeacherPermissions.Journal)) return false;
        if (await Teaches(t.Id, classId, subjectId)) return true;
        if (dates.Count == 0) return await LessonSubstitutionService.CoversAsync(db, t.Id, classId, subjectId, null);
        foreach (var date in dates)
            if (!await LessonSubstitutionService.CoversAsync(db, t.Id, classId, subjectId, date)) return false;
        return true;
    }

    // Guruh chati o'qituvchidan butunlay olib tashlandi (mijoz, 2026-10-11) — chat faqat admin
    // panelida (Future → Guruh chati, /api/admin/messages/chat).

    // ---------- Topshiriqlar / testlar (o'qituvchi yaratadi) ----------

    /// <summary>O'qituvchining o'zi yaratgan topshiriqlari.</summary>
    [HttpGet("assignments")]
    public async Task<ActionResult<IEnumerable<AssignmentDto>>> Assignments()
    {
        if (!await HasPerm(TeacherPermissions.Assignments)) return Forbid();
        var uid = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        return await AssignmentService.ListForTeacherAsync(db, uid);
    }

    [HttpPost("assignments")]
    public async Task<ActionResult<AssignmentDto>> CreateAssignment(SaveAssignmentRequest req)
    {
        if (!await HasPerm(TeacherPermissions.Assignments)) return Forbid();
        if (string.IsNullOrWhiteSpace(req.Title)) return BadRequest(new { message = "Topshiriq nomi kerak" });
        if (req.ClassIds is null || req.ClassIds.Count == 0)
            return BadRequest(new { message = "Kamida bitta sinf tanlang" });
        if (AssignmentService.CheckQuestions(req.Format, req.Questions).Problem is { } problem)
            return BadRequest(new { message = problem });
        var uid = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        return await AssignmentService.CreateAsync(db, uid, req);
    }

    [HttpPut("assignments/{id}")]
    public async Task<IActionResult> UpdateAssignment(string id, SaveAssignmentRequest req)
    {
        if (!await HasPerm(TeacherPermissions.Assignments)) return Forbid();
        var uid = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var a = await db.Assignments.FindAsync(id);
        if (a is null) return NotFound();
        if (a.CreatedByUserId != uid) return Forbid(); // faqat o'zinikini tahrirlaydi
        if (string.IsNullOrWhiteSpace(req.Title)) return BadRequest(new { message = "Topshiriq nomi kerak" });
        if (AssignmentService.CheckQuestions(req.Format, req.Questions).Problem is { } problem)
            return BadRequest(new { message = problem });
        await AssignmentService.UpdateAsync(db, id, req);
        return NoContent();
    }

    // ---------- Bulk import of test questions (docs/modules/test-import.md) ----------

    /// <summary>
    /// Reads test questions from text, Word, Excel or JSON and returns them to the form —
    /// NOTHING is written; the teacher checks them and saves the assignment as usual.
    /// Multipart <c>file</c> (.xlsx/.docx/.txt/.json, ≤ 10 MB) or JSON <c>{ text }</c>.
    /// </summary>
    [HttpPost("assignments/questions/parse")]
    [RequestSizeLimit(AssignmentQuestionImport.MaxRequestBytes)]
    public async Task<ActionResult<AssignmentQuestionParseResultDto>> ParseAssignmentQuestions(CancellationToken ct)
    {
        if (!await HasPerm(TeacherPermissions.Assignments)) return Forbid();
        return await AssignmentQuestionParsing.ParseAsync(Request, ct);
    }

    /// <summary>The Excel template (<c>test_savollari_shablon.xlsx</c>) — for the web portal and a browser.</summary>
    [HttpGet("assignments/questions/template")]
    public async Task<IActionResult> AssignmentQuestionsTemplate()
    {
        if (!await HasPerm(TeacherPermissions.Assignments)) return Forbid();
        return File(AssignmentQuestionImport.Template(), QuestionImportService.XlsxMime,
            AssignmentQuestionImport.TemplateFileName);
    }

    /// <summary>
    /// The same template to the teacher's own Telegram chat (Mini App) — downloads inside
    /// Telegram are unreliable. Same route and answers as <see cref="HomeroomDebtsToTelegram"/>:
    /// 409 — Telegram not linked; 503 — bot not configured; 502 — Telegram refused the file.
    /// </summary>
    [HttpPost("assignments/questions/template/telegram")]
    [EnableRateLimiting("telegram")]
    public async Task<IActionResult> AssignmentQuestionsTemplateToTelegram(CancellationToken ct = default)
    {
        var t = await Me();
        if (t is null || !t.Permissions.Contains(TeacherPermissions.Assignments)) return Forbid();

        var chats = await PenaltyNotifier.RecipientsAsync(db, EmployeeKind.Teacher, t.Id, ct);
        if (chats.Count == 0)
            return Conflict(new
            {
                code = "telegram_not_linked",
                message = "Telegram hisobingiz ulanmagan. Ilovani Telegram ichidan oching.",
            });
        if (!telegram.IsConfigured)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                code = "telegram_not_configured",
                message = "Telegram bot sozlanmagan. Maktab ma'muriyatiga murojaat qiling.",
            });

        var bytes = AssignmentQuestionImport.Template();
        const string caption = "Test savollari shabloni — to'ldirib, «Vazifalar» → «Ommaviy yuklash» orqali yuklang.";
        var delivered = false;
        foreach (var chat in chats)
            delivered |= await telegram.SendDocumentAsync(chat, bytes, AssignmentQuestionImport.TemplateFileName, caption, ct);

        return delivered
            ? Ok(new { sent = true })
            : StatusCode(StatusCodes.Status502BadGateway, new
            {
                code = "telegram_send_failed",
                message = "Telegram faylni qabul qilmadi. Botga /start yozib, qayta urinib ko'ring.",
            });
    }

    [HttpDelete("assignments/{id}")]
    public async Task<IActionResult> DeleteAssignment(string id)
    {
        if (!await HasPerm(TeacherPermissions.Assignments)) return Forbid();
        var uid = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var a = await db.Assignments.FindAsync(id);
        if (a is null) return NotFound();
        if (a.CreatedByUserId != uid) return Forbid();
        await AssignmentService.DeleteAsync(db, id);
        return NoContent();
    }

    /// <summary>Topshiriq materiali sifatida fayl yuklash (PDF/rasm/doc, maks ~20MB).</summary>
    [HttpPost("uploads")]
    [RequestSizeLimit(20_000_000)]
    public async Task<ActionResult<UploadedFileDto>> Upload(IFormFile file)
    {
        if (!await HasPerm(TeacherPermissions.Assignments)) return Forbid();
        if (Application.Services.UploadGuard.Validate(file) is { } error)
            return BadRequest(new { message = error });

        var dir = System.IO.Path.Combine(env.ContentRootPath, "uploads");
        System.IO.Directory.CreateDirectory(dir);
        var stored = Application.Services.UploadGuard.SafeName(file);
        await using (var fs = System.IO.File.Create(System.IO.Path.Combine(dir, stored)))
            await file.CopyToAsync(fs);

        return new UploadedFileDto(file.FileName, $"/uploads/{stored}", file.Length, file.ContentType ?? "");
    }

    /// <summary>Topshiriq natijalari — kim bajardi/bajarmadi (faqat o'zining topshirig'i).</summary>
    [HttpGet("assignments/{id}/results")]
    public async Task<ActionResult<AssignmentResultDto>> AssignmentResults(string id)
    {
        if (!await HasPerm(TeacherPermissions.Assignments)) return Forbid();
        var uid = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var a = await db.Assignments.FindAsync(id);
        if (a is null) return NotFound();
        if (a.CreatedByUserId != uid) return Forbid();
        var res = await AssignmentService.GetResultsAsync(db, id);
        return res is null ? NotFound() : res;
    }

    /// <summary>O'quvchining bajarish holatini belgilash (bajardi/bajarmadi + ixtiyoriy ball).</summary>
    [HttpPut("assignments/{id}/submissions/{studentId}")]
    public async Task<IActionResult> SetSubmission(string id, string studentId, SetSubmissionRequest req)
    {
        if (!await HasPerm(TeacherPermissions.Assignments)) return Forbid();
        var uid = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        var a = await db.Assignments.FindAsync(id);
        if (a is null) return NotFound();
        if (a.CreatedByUserId != uid) return Forbid();
        await AssignmentService.SetSubmissionAsync(db, id, studentId, req.Completed, req.Score);
        return NoContent();
    }

    /// <summary>Topshiriq turlari (faqat o'qish) — topshiriq formasidagi dropdown uchun.</summary>
    [HttpGet("assignment-types")]
    public async Task<ActionResult<IEnumerable<AssignmentTypeDto>>> AssignmentTypes()
    {
        if (!await HasPerm(TeacherPermissions.Assignments)) return Forbid();
        return await db.AssignmentTypes.Select(t => new AssignmentTypeDto(t.Id, t.Name)).ToListAsync();
    }

    // ---------- Fan progresi (o'zi o'tgan darslar) ----------

    /// <summary>
    /// O'qituvchining o'tilgan darslar progresi — umumiy (o'tilgan/reja) + har bir
    /// (sinf, fan, guruh) kesimi bo'yicha yoyilma. Reja jadvaldan, o'tilgan jurnaldan ("dars o'tildi").
    /// </summary>
    [HttpGet("progress")]
    public async Task<ActionResult<TeacherProgressDto>> Progress([FromQuery] int? quarter)
    {
        var t = await Me();
        if (t is null) return NotFound();
        var (curQ, _) = await PortalSchedule.CurrentQuarterWeekAsync(db);
        return await SubjectProgressService.ForTeacherAsync(db, t.Id, quarter ?? curQ);
    }

    // ---------- Taklif va shikoyatlar (o'qituvchi → admin) ----------

    /// <summary>
    /// O'qituvchi taklif yoki shikoyat yuboradi (matn + ixtiyoriy rasm). Admin/superadmin
    /// "Taklif va shikoyatlar" bo'limida ko'radi (yuboruvchi = o'qituvchi).
    /// </summary>
    [HttpPost("feedback")]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> SubmitFeedback(
        [FromForm] string type, [FromForm] string text, IFormFile? image, [FromForm] string? departmentId = null)
    {
        var t = await Me();
        if (t is null) return NotFound();
        var body = (text ?? "").Trim();
        if (body.Length == 0) return BadRequest(new { message = "Matn bo'sh" });
        if (body.Length > FeedbackWorkflowService.MaxText)
            return BadRequest(new { message = $"Matn {FeedbackWorkflowService.MaxText} belgidan oshmasin" });
        if (image is not null && Application.Services.UploadGuard.Validate(image) is { } imgError)
            return BadRequest(new { message = imgError });

        string? imageUrl = null;
        if (image is { Length: > 0 })
        {
            var dir = System.IO.Path.Combine(env.ContentRootPath, "uploads");
            System.IO.Directory.CreateDirectory(dir);
            var stored = Application.Services.UploadGuard.SafeName(image);
            await using var fs = System.IO.File.Create(System.IO.Path.Combine(dir, stored));
            await image.CopyToAsync(fs);
            imageUrl = $"/uploads/{stored}";
        }

        var uid = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var item = new Feedback
        {
            StudentId = "",
            ParentName = "",
            SenderRole = "teacher",
            SenderName = t.FullName,
            TeacherId = t.Id,
            Type = type == "complaint" ? "complaint" : "suggestion",
            Text = body,
            ImageUrl = imageUrl,
            CreatedAt = AppClock.Now,
            Status = FeedbackStatus.New,
            SenderUserId = uid,
            DepartmentId = await FeedbackWorkflowService.ChosenDepartmentAsync(db, departmentId),
        };
        db.Feedbacks.Add(item);
        db.FeedbackEvents.Add(FeedbackWorkflowService.Received(item, uid ?? "", t.FullName));
        await db.SaveChangesAsync();
        await new FeedbackNotifier(db,
                HttpContext.RequestServices.GetRequiredService<TelegramService>(),
                HttpContext.RequestServices.GetRequiredService<ILogger<FeedbackNotifier>>())
            .NewAsync(item);
        return NoContent();
    }

    // ---------- So'rovnomalar (2026-10-07) ----------

    /// <summary>Open polls for teachers — with the management members a question may rate.</summary>
    [HttpGet("polls")]
    public async Task<ActionResult<IEnumerable<PortalPollDto>>> Polls(CancellationToken ct)
    {
        var t = await Me();
        if (t is null) return NotFound();
        var managers = await PollService.ManagersAsync(db, t.UserId, ct);
        return await PollService.OpenForAsync(db, PollRespondentOf(t), [], managers, ct);
    }

    [HttpPost("polls/{id:guid}")]
    public async Task<IActionResult> AnswerPoll(Guid id, PollSubmitRequest req, CancellationToken ct)
    {
        var t = await Me();
        if (t is null) return NotFound();
        var managers = (await PollService.ManagersAsync(db, t.UserId, ct)).Select(m => m.Id).ToList();
        var (status, error) = await PollService.SubmitAsync(db, id, PollRespondentOf(t), req, [], managers, ct);
        return error is null ? NoContent() : StatusCode(status, new { message = error });
    }

    private static PollRespondent PollRespondentOf(Teacher t) =>
        new(PollAudience.Teachers, $"teacher:{t.Id}", null, t.Id, null);

    /// <summary>"Mening murojaatlarim" — the teacher's own items with status and answer (2026-10-07).</summary>
    [HttpGet("feedback")]
    public async Task<ActionResult<IEnumerable<MyFeedbackDto>>> MyFeedback(CancellationToken ct)
    {
        var t = await Me();
        if (t is null) return NotFound();
        var uid = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
        return await FeedbackWorkflowService.MineAsync(db, uid, t.Id, ct);
    }

    /// <summary>The departments a teacher can address (bo'limlar).</summary>
    [HttpGet("feedback/departments")]
    public async Task<ActionResult<IEnumerable<FeedbackDepartmentOptionDto>>> FeedbackDepartments(CancellationToken ct) =>
        await FeedbackWorkflowService.OptionsAsync(db, ct);

    // ---------- LMS (Ta'lim) — FAQAT KO'RISH + progress ----------
    // O'qituvchi LMS kontentini yaratmaydi (uni admin qiladi); faqat o'zi dars beradigan
    // (yoki rahbarlik qiladigan) sinflarning materialini va o'quvchilar tugatishini ko'radi.

    /// <summary>O'qituvchi dars beradigan/rahbarlik qiladigan sinflar id'lari (jadval + rahbarlik).</summary>
    private async Task<HashSet<string>> TaughtClassIdsAsync(Teacher t)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var templates = await db.ScheduleTemplates.Include(x => x.Lessons).ToListAsync();
        foreach (var tpl in templates)
            if (tpl.Lessons.Any(l => l.TeacherId == t.Id))
                ids.Add(tpl.ClassId);
        foreach (var (id, _) in await HomeroomDirectory.ClassesOfAsync(db, t.Id))
            ids.Add(id);
        return ids;
    }

    /// <summary>O'qituvchi sinflaridagi LMS fanlar. ?classId= bilan bitta sinfga filtrlash mumkin.</summary>
    [HttpGet("lms/subjects")]
    public async Task<ActionResult<IEnumerable<LmsSubjectDto>>> LmsSubjects([FromQuery] string? classId)
    {
        var t = await Me();
        if (t is null) return NotFound();

        var taught = await TaughtClassIdsAsync(t);
        if (!string.IsNullOrEmpty(classId))
        {
            if (!taught.Contains(classId)) return Forbid();
            taught = new HashSet<string>(StringComparer.Ordinal) { classId };
        }

        var subjects = await db.LmsSubjects.Include(s => s.Modules).ThenInclude(m => m.Topics)
            .Where(s => taught.Contains(s.ClassId))
            .OrderBy(s => s.CreatedAt).ToListAsync();
        var classNames = await db.Classes.Where(c => taught.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name);

        return subjects.Select(s => new LmsSubjectDto(
            s.Id, s.ClassId, classNames.GetValueOrDefault(s.ClassId, ""),
            s.Title, s.Description, s.UnlockMode, s.BatchSize,
            s.Modules.Sum(m => m.Topics.Count), s.CreatedAt.ToString("o"))).ToList();
    }

    /// <summary>Fanning mavzulari (to'liq kontent — o'qituvchiga hammasi ochiq). Tugatgan o'quvchi soni bilan.</summary>
    [HttpGet("lms/subjects/{subjectId}/topics")]
    public async Task<ActionResult<IEnumerable<LmsTopicDto>>> LmsTopics(string subjectId)
    {
        var t = await Me();
        if (t is null) return NotFound();
        var subject = await db.LmsSubjects.FindAsync(subjectId);
        if (subject is null) return NotFound();
        if (!(await TaughtClassIdsAsync(t)).Contains(subject.ClassId)) return Forbid();

        // Mavzular fan modullari orqali yig'iladi (modul → mavzu tartibida).
        var modules = await db.LmsModules.Include(m => m.Topics).ThenInclude(t => t.Materials)
            .Where(m => m.SubjectId == subjectId).OrderBy(m => m.Order).ToListAsync();
        var topics = modules.SelectMany(m => m.Topics.OrderBy(x => x.Order)).ToList();
        var topicIds = topics.Select(x => x.Id).ToList();
        var completedMap = (await db.LmsProgresses
                .Where(p => topicIds.Contains(p.TopicId))
                .GroupBy(p => p.TopicId)
                .Select(g => new { Id = g.Key, Count = g.Count() })
                .ToListAsync())
            .ToDictionary(x => x.Id, x => x.Count);

        return topics.Select(x => new LmsTopicDto(
            x.Id, x.ModuleId, x.Title, x.Description, x.VideoUrl, x.TextContent, x.Order,
            x.Materials.Select(m => new LmsMaterialRowDto(m.Id, m.Name, m.Url, m.Size, m.ContentType)).ToList(),
            completedMap.GetValueOrDefault(x.Id, 0))).ToList();
    }

    /// <summary>Fan bo'yicha o'quvchilar progress matritsasi: kim qaysi mavzuni tugatgan.</summary>
    [HttpGet("lms/subjects/{subjectId}/progress")]
    public async Task<ActionResult<LmsProgressReportDto>> LmsProgress(string subjectId)
    {
        var t = await Me();
        if (t is null) return NotFound();
        var subject = await db.LmsSubjects.FindAsync(subjectId);
        if (subject is null) return NotFound();
        if (!(await TaughtClassIdsAsync(t)).Contains(subject.ClassId)) return Forbid();

        var cls = await db.Classes.FindAsync(subject.ClassId);
        if (cls is null) return NotFound();

        var modules = await db.LmsModules.Include(m => m.Topics)
            .Where(m => m.SubjectId == subjectId).OrderBy(m => m.Order).ToListAsync();
        var topics = modules.SelectMany(m => m.Topics.OrderBy(x => x.Order)).ToList();
        var topicIds = topics.Select(x => x.Id).ToList();

        var students = await db.Students
            .Where(s => s.ClassName == cls.Name && !s.IsArchived)
            .OrderBy(s => s.FullName).ToListAsync();
        var studentIds = students.Select(s => s.Id).ToList();

        var byStudent = (await db.LmsProgresses
                .Where(p => topicIds.Contains(p.TopicId) && studentIds.Contains(p.StudentId))
                .ToListAsync())
            .GroupBy(p => p.StudentId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.TopicId).ToList());

        return new LmsProgressReportDto(
            topics.Select(x => new LmsTopicBriefDto(x.Id, x.Title, x.Order)).ToList(),
            students.Select(s =>
            {
                var done = byStudent.GetValueOrDefault(s.Id, new List<string>());
                return new LmsStudentProgressDto(s.Id, s.FullName, done, done.Count, topics.Count);
            }).ToList());
    }
}
