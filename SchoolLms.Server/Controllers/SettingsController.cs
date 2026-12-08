using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolLms.Infrastructure.Data;
using SchoolLms.Application.Dtos;
using SchoolLms.Domain;
using SchoolLms.Application.Services;

namespace SchoolLms.Server.Controllers;

[ApiController]
[Authorize]
[AdminPerm("settings")]
[Route("api/admin/settings")]
public class SettingsController(
    AppDbContext db, TelegramService telegram, ContractService contracts, AuditService audit) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<SchoolSettingsDto>> Get()
    {
        var quarters = await db.Quarters.OrderBy(q => q.Quarter)
            .Select(q => new QuarterPeriodDto(q.Quarter, q.StartDate, q.EndDate, q.GradesOpen)).ToListAsync();
        var lessonTimes = await db.LessonTimes.OrderBy(t => t.Period)
            .Select(t => new LessonTimeDto(t.Period, t.StartTime, t.EndTime)).ToListAsync();
        var reasons = await db.AbsenceReasons
            .Select(r => new AbsenceReasonDto(r.Id, r.Name, r.Short, r.IsLate, r.Excuse)).ToListAsync();
        var excusedDays = await db.SchoolMeta.AsNoTracking().Select(m => (int?)m.LeaderboardExcusedDays).FirstOrDefaultAsync()
            ?? new SchoolMeta().LeaderboardExcusedDays;
        return new SchoolSettingsDto(quarters, lessonTimes, reasons, await BellScheduleService.ListAsync(db), excusedDays);
    }

    [HttpPut("quarters")]
    public async Task<IActionResult> SaveQuarters(SaveQuartersRequest req)
    {
        db.Quarters.RemoveRange(db.Quarters);
        db.Quarters.AddRange(req.Quarters.Select(q => new QuarterPeriod
        {
            Quarter = q.Quarter,
            StartDate = q.StartDate,
            EndDate = q.EndDate,
            GradesOpen = q.GradesOpen,
        }));
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPut("lesson-times")]
    public async Task<IActionResult> SaveLessonTimes(SaveLessonTimesRequest req)
    {
        db.LessonTimes.RemoveRange(db.LessonTimes);
        db.LessonTimes.AddRange(req.LessonTimes.Select(t => new LessonTime
        {
            Period = t.Period,
            StartTime = t.StartTime,
            EndTime = t.EndTime,
        }));
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Qo'shimcha qo'ng'iroq jadvallari (2026-10-11) ----------

    [HttpGet("bell-schedules")]
    public Task<BellSchedulesDto> BellSchedules(CancellationToken ct) => BellScheduleService.OverviewAsync(db, ct);

    [HttpPost("bell-schedules")]
    public Task<IActionResult> CreateBellSchedule(SaveBellScheduleRequest req, CancellationToken ct) =>
        SaveBellSchedule(null, req, ct);

    [HttpPut("bell-schedules/{id:guid}")]
    public Task<IActionResult> UpdateBellSchedule(Guid id, SaveBellScheduleRequest req, CancellationToken ct) =>
        SaveBellSchedule(id, req, ct);

    [HttpDelete("bell-schedules/{id:guid}")]
    public async Task<IActionResult> DeleteBellSchedule(Guid id, CancellationToken ct) =>
        await BellScheduleService.DeleteAsync(db, id, ct) ? NoContent() : NotFound();

    private async Task<IActionResult> SaveBellSchedule(Guid? id, SaveBellScheduleRequest req, CancellationToken ct)
    {
        var (schedule, error) = await BellScheduleService.SaveAsync(db, id, req, ct);
        if (error is not null) return BadRequest(new { message = error });
        return schedule is null ? NotFound() : Ok(schedule);
    }

    [HttpGet("school")]
    public async Task<ActionResult<SchoolInfoDto>> GetSchool()
    {
        var m = await db.SchoolMeta.FirstOrDefaultAsync();
        return new SchoolInfoDto(
            m?.Name ?? "", m?.Director ?? "", m?.Phone ?? "", m?.Email ?? "",
            m?.Address ?? "", m?.Region ?? "", m?.District ?? "");
    }

    [HttpPut("school")]
    public async Task<IActionResult> SaveSchool(SchoolInfoDto req)
    {
        var m = await db.SchoolMeta.FirstOrDefaultAsync();
        if (m is null)
        {
            m = new SchoolMeta();
            db.SchoolMeta.Add(m);
        }
        m.Name = req.Name;
        m.Director = req.Director;
        m.Phone = req.Phone;
        m.Email = req.Email;
        m.Address = req.Address;
        m.Region = req.Region;
        m.District = req.District;
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Umumiy sozlama bayroqlari (§5.5) ----------
    //
    //  NEGA `AdminOrSuper`, `AdminPerm("settings")` NING O'ZI EMAS
    //  ----------------------------------------------------------
    //  `AdminPerm` xodimga (staff) HAR QANDAY bo'limni O'QISHga ruxsat beradi —
    //  bo'limlararo bog'liqliklar uchun shunday qilingan. Bu to'rtta bayroq esa
    //  maktabning pul va ma'lumot qoidalarini o'zgartiradi (qarzdorni arxivlash,
    //  ota-onadan baholarni yashirish), ya'ni ularni ko'rish ham, yozish ham
    //  faqat admin/superadmin ishi. Ikkala atribut birga ishlaydi: rol filtri
    //  ustiga qo'shiladi, undan ayirilmaydi.

    // Rol orqali: o'qish — sozlama sahifasini ko'ra oladigan xodim ham; saqlash —
    // `AdminPerm("settings")` (to'liq ruxsat). 2026-09-26.
    [HttpGet("general")]
    public async Task<ActionResult<GeneralSettingsDto>> GetGeneral(CancellationToken ct = default)
    {
        var m = await db.SchoolMeta.AsNoTracking().FirstOrDefaultAsync(ct);
        // Qator umuman yo'q bo'lsa — entity sukutlari (ParityModel.cs dagi DEFAULT'lar
        // bilan bir xil): ikkita darvoza o'chiq, ikkitasi yoqiq.
        m ??= new SchoolMeta();
        return GeneralDto(m);
    }

    private static GeneralSettingsDto GeneralDto(SchoolMeta m) => new(
        m.ArchiveOnlyNonDebtorStudents,
        m.MakeAttendanceReasonRequired,
        m.IsStudentGradeRequired,
        m.ShowLearningProgressInParentDashboard,
        m.TeachersMarkAttendance);

    [HttpPut("general")]
    public async Task<ActionResult<GeneralSettingsDto>> SaveGeneral(
        GeneralSettingsDto req, CancellationToken ct = default)
    {
        var m = await db.SchoolMeta.FirstOrDefaultAsync(ct);
        if (m is null)
        {
            // Qator AVVAL alohida yoziladi. Sabab: ikkita bayroqda baza DEFAULT'i `true`
            // (ParityModel.cs), EF esa YANGI qatorda CLR sukutiga (`false`) teng qiymatni
            // "berilmagan" deb hisoblab ustunni INSERT'dan tushirib qoldiradi — ya'ni
            // "o'chirish" jimgina "yoqiq" bo'lib yozilardi. UPDATE da bu muammo yo'q.
            m = new SchoolMeta();
            db.SchoolMeta.Add(m);
            await db.SaveChangesAsync(ct);
        }

        m.ArchiveOnlyNonDebtorStudents = req.ArchiveOnlyNonDebtorStudents;
        m.MakeAttendanceReasonRequired = req.MakeAttendanceReasonRequired;
        m.IsStudentGradeRequired = req.IsStudentGradeRequired;
        m.ShowLearningProgressInParentDashboard = req.ShowLearningProgressInParentDashboard;
        // Missing = unchanged: a client older than the flag (2026-10-15) does not send it.
        if (req.TeachersMarkAttendance is { } teachersMark) m.TeachersMarkAttendance = teachersMark;
        await db.SaveChangesAsync(ct);

        return GeneralDto(m);
    }

    // ---------- Telegram bot ----------

    [HttpGet("telegram")]
    public async Task<ActionResult<TelegramSettingsDto>> GetTelegram()
    {
        var m = await db.SchoolMeta.FirstOrDefaultAsync();
        return TelegramDto(m);
    }

    /// <summary>
    /// The token never leaves the server again (2026-10-13: it was stolen, and this screen showed it in
    /// full to everyone with the settings key) — only the bot id and the last three characters.
    /// </summary>
    private TelegramSettingsDto TelegramDto(SchoolMeta? m) =>
        new("", m?.TelegramBotUsername ?? "", m?.TelegramBotName ?? "", telegram.IsConfigured,
            TokenHint(m?.TelegramBotToken));

    internal static string TokenHint(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return "";
        var t = token.Trim();
        var colon = t.IndexOf(':');
        var id = colon > 0 ? t[..colon] : "";
        return t.Length > 3 ? $"{id}:…{t[^3..]}" : "…";
    }

    [HttpPut("telegram")]
    public async Task<ActionResult<TelegramSettingsDto>> SaveTelegram(SaveTelegramSettingsRequest req)
    {
        var m = await db.SchoolMeta.FirstOrDefaultAsync();
        if (m is null)
        {
            m = new SchoolMeta();
            db.SchoolMeta.Add(m);
        }
        // An empty field keeps the stored token: the screen no longer receives it, so saving the
        // username alone must not wipe it (and stop the bot).
        var newToken = (req.BotToken ?? "").Trim();
        var tokenChanged = newToken.Length > 0 && newToken != m.TelegramBotToken;
        if (newToken.Length > 0) m.TelegramBotToken = newToken;
        m.TelegramBotUsername = (req.BotUsername ?? "").Trim().TrimStart('@');
        m.TelegramBotName = (req.BotName ?? "").Trim();
        if (tokenChanged)
            audit.Record("TelegramBot", "token", "update",
                $"Telegram bot tokeni almashtirildi ({TokenHint(m.TelegramBotToken)})");
        await db.SaveChangesAsync();

        // Ishlab turgan xizmat (va bot) darrov yangi tokenni ishlatishi uchun keshni yangilaymiz.
        telegram.Set(m.TelegramBotToken, m.TelegramBotUsername, m.TelegramBotName);

        return TelegramDto(m);
    }

    // ---------- Turniket / FaceID integratsiyasi ----------

    [HttpGet("turnstile")]
    public async Task<ActionResult<TurnstileSettingsDto>> GetTurnstile()
    {
        var m = await db.SchoolMeta.FirstOrDefaultAsync();
        var teachers = (await db.Teachers.Where(t => !t.IsArchived).OrderBy(t => t.FullName).ToListAsync())
            .Select(t => new TeacherDeviceMapDto(t.Id, t.FullName, t.DeviceUserId)).ToList();
        return new TurnstileSettingsDto(
            m?.TurnstileEnabled ?? false,
            string.IsNullOrEmpty(m?.TurnstileVendor) ? "hikvision" : m!.TurnstileVendor,
            m?.TurnstileHost ?? "", m?.TurnstilePort ?? 80, m?.TurnstileUsername ?? "",
            !string.IsNullOrEmpty(m?.TurnstilePassword),
            string.IsNullOrEmpty(m?.WorkStartTime) ? "08:30" : m!.WorkStartTime,
            m?.LateGraceMinutes ?? 10, m?.TurnstileLastSync ?? "", teachers);
    }

    [HttpPut("turnstile")]
    public async Task<ActionResult<TurnstileSettingsDto>> SaveTurnstile(SaveTurnstileSettingsRequest req)
    {
        var m = await db.SchoolMeta.FirstOrDefaultAsync();
        if (m is null) { m = new SchoolMeta(); db.SchoolMeta.Add(m); }
        m.TurnstileEnabled = req.Enabled;
        m.TurnstileVendor = (req.Vendor ?? m.TurnstileVendor).Trim().ToLowerInvariant();
        m.TurnstileHost = (req.Host ?? "").Trim();
        m.TurnstilePort = req.Port is > 0 ? req.Port.Value : 80;
        m.TurnstileUsername = (req.Username ?? "").Trim();
        // Parol bo'sh kelsa — eskisi saqlanadi (UI parolni qaytarmaydi).
        if (!string.IsNullOrEmpty(req.Password)) m.TurnstilePassword = req.Password;
        if (!string.IsNullOrEmpty(req.WorkStartTime)) m.WorkStartTime = req.WorkStartTime.Trim();
        if (req.LateGraceMinutes is >= 0) m.LateGraceMinutes = req.LateGraceMinutes.Value;

        // O'qituvchi ↔ qurilma ID moslamasi.
        if (req.Teachers is not null)
        {
            var byId = await db.Teachers.ToDictionaryAsync(t => t.Id);
            foreach (var map in req.Teachers)
                if (byId.TryGetValue(map.TeacherId, out var te))
                    te.DeviceUserId = (map.DeviceUserId ?? "").Trim();
        }
        await db.SaveChangesAsync();
        return await GetTurnstile();
    }

    // ---------- GPS (avtobus kuzatuvi) integratsiyasi ----------

    [HttpGet("gps")]
    public async Task<ActionResult<GpsSettingsDto>> GetGps()
    {
        var m = await db.SchoolMeta.FirstOrDefaultAsync();
        var busCount = await db.Buses.CountAsync();
        return new GpsSettingsDto(
            m?.GpsEnabled ?? false, m?.GpsIngestToken ?? "",
            m?.GpsOnlineMinutes ?? 5, m?.GpsStopRadiusM ?? 60, m?.GpsStopMinMinutes ?? 3, busCount);
    }

    [HttpPut("gps")]
    public async Task<ActionResult<GpsSettingsDto>> SaveGps(SaveGpsSettingsRequest req)
    {
        var m = await db.SchoolMeta.FirstOrDefaultAsync();
        if (m is null) { m = new SchoolMeta(); db.SchoolMeta.Add(m); }
        m.GpsEnabled = req.Enabled;
        m.GpsIngestToken = (req.IngestToken ?? "").Trim();
        if (req.OnlineMinutes is > 0) m.GpsOnlineMinutes = req.OnlineMinutes.Value;
        if (req.StopRadiusM is > 0) m.GpsStopRadiusM = req.StopRadiusM.Value;
        if (req.StopMinMinutes is > 0) m.GpsStopMinMinutes = req.StopMinMinutes.Value;
        await db.SaveChangesAsync();
        return await GetGps();
    }

    // ---------- Kamera (videokuzatuv) integratsiyasi ----------

    [HttpGet("cameras")]
    public async Task<ActionResult<CameraSettingsDto>> GetCameras()
    {
        var m = await db.SchoolMeta.FirstOrDefaultAsync();
        var count = await db.Cameras.CountAsync();
        return new CameraSettingsDto(m?.CameraEnabled ?? false, count);
    }

    [HttpPut("cameras")]
    public async Task<ActionResult<CameraSettingsDto>> SaveCameras(SaveCameraSettingsRequest req)
    {
        var m = await db.SchoolMeta.FirstOrDefaultAsync();
        if (m is null) { m = new SchoolMeta(); db.SchoolMeta.Add(m); }
        m.CameraEnabled = req.Enabled;
        await db.SaveChangesAsync();
        return await GetCameras();
    }

    // ---------- Shartnoma raqamlash qoidasi (K-6) ----------
    //
    //  `auto` — raqam tizim tomonidan generatsiya qilinadi (StudentContractsController
    //  ning NextNumberAsync'i), forma maydoni faqat o'qish uchun. `manual` — xodim
    //  o'zi kiritadi; unikallik BAZA darajasida ham ta'minlangan
    //  (`ux_student_contracts_number` — qisman unikal indeks, faqat raqam berilganda),
    //  ilova qatlami esa uni oldindan tekshirib, tushunarli xato qaytaradi
    //  (`StudentContractsController.NumberTakenMessage`).

    public const string ContractNumberModeInvalidMessage = "Nomerlash rejimi noto'g'ri (auto yoki manual bo'lsin)";

    [HttpGet("contracts")]
    public async Task<ActionResult<ContractNumberSettingsDto>> GetContractNumbering(CancellationToken ct = default)
    {
        var mode = await contracts.GetNumberModeAsync(ct);
        return new ContractNumberSettingsDto(mode);
    }

    [HttpPut("contracts")]
    public async Task<ActionResult<ContractNumberSettingsDto>> SaveContractNumbering(
        SaveContractNumberSettingsRequest req, CancellationToken ct = default)
    {
        var mode = (req.NumberMode ?? "").Trim().ToLowerInvariant();
        if (!ContractNumberMode.IsValid(mode))
            return BadRequest(new { message = ContractNumberModeInvalidMessage });

        var m = await db.SchoolMeta.FirstOrDefaultAsync(ct);
        if (m is null) { m = new SchoolMeta(); db.SchoolMeta.Add(m); }
        m.ContractNumberMode = mode;
        await db.SaveChangesAsync(ct);

        return new ContractNumberSettingsDto(mode);
    }

    [HttpPut("absence-reasons")]
    public async Task<IActionResult> SaveAbsenceReasons(SaveAbsenceReasonsRequest req)
    {
        // Mavjud id'larni saqlab qolamiz (jurnal yozuvlari reasonId orqali bog'langan).
        // Intizomiy ball (Points) "Ball sabablar"da belgilanadi — bu yerda qayta yaratilganda
        // id bo'yicha eski ballni saqlab qolamiz (aks holda 0 ga tushib qolardi).
        var old = await db.AbsenceReasons.ToDictionaryAsync(r => r.Id, r => new { r.Points, r.Excuse });
        db.AbsenceReasons.RemoveRange(db.AbsenceReasons);
        db.AbsenceReasons.AddRange(req.AbsenceReasons.Select(r => new AbsenceReason
        {
            Id = string.IsNullOrWhiteSpace(r.Id) ? Guid.NewGuid().ToString() : r.Id,
            Name = r.Name,
            Short = r.Short,
            IsLate = r.IsLate,
            Points = old.GetValueOrDefault(r.Id)?.Points ?? 0,
            // Reytingdagi turi (2026-12-07): kech keldi — har doim oddiy; yuborilmasa — avvalgisi qoladi.
            Excuse = r.IsLate ? AbsenceExcuse.None
                : r.Excuse is { } ex && Enum.IsDefined(ex) ? ex
                : old.GetValueOrDefault(r.Id)?.Excuse ?? AbsenceExcuse.None,
        }));
        if (req.LeaderboardExcusedDays is { } days)
        {
            if (days is < 0 or > 365) return BadRequest(new { message = "Kunlar soni 0 dan 365 gacha bo'lishi kerak." });
            var meta = await db.SchoolMeta.FirstOrDefaultAsync();
            if (meta is null) db.SchoolMeta.Add(meta = new SchoolMeta());
            meta.LeaderboardExcusedDays = days;
        }
        await db.SaveChangesAsync();
        return NoContent();
    }

    // ---------- Topshiriq turlari ----------

    [HttpGet("assignment-types")]
    public async Task<ActionResult<IEnumerable<AssignmentTypeDto>>> GetAssignmentTypes() =>
        await db.AssignmentTypes.Select(t => new AssignmentTypeDto(t.Id, t.Name)).ToListAsync();

    [HttpPut("assignment-types")]
    public async Task<IActionResult> SaveAssignmentTypes(SaveAssignmentTypesRequest req)
    {
        // Mavjud id'larni saqlaymiz (topshiriqlar TypeId orqali bog'langan).
        db.AssignmentTypes.RemoveRange(db.AssignmentTypes);
        db.AssignmentTypes.AddRange(req.Types
            .Where(t => !string.IsNullOrWhiteSpace(t.Name))
            .Select(t => new AssignmentType
            {
                Id = string.IsNullOrWhiteSpace(t.Id) ? Guid.NewGuid().ToString() : t.Id,
                Name = t.Name.Trim(),
            }));
        await db.SaveChangesAsync();
        return NoContent();
    }
}
