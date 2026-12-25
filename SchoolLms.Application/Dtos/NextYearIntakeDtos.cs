namespace SchoolLms.Application.Dtos;

public record SchoolYearsDto(string Current, string Next);

/// <summary>Kelgusi yildagi bitta sinf darajasi.</summary>
/// <param name="Seats">Umumiy joy; null — sig'imi kiritilmagan sinf bor yoki sinfning o'zi yo'q.</param>
/// <param name="Staying">Ko'tarilib keladigan hozirgi o'quvchilar (1-sinfda 0).</param>
/// <param name="Applied">Shu yilga belgilangan, rad qilinmagan lidlar.</param>
/// <param name="Left">Seats − Staying − Applied (manfiy bo'lishi mumkin).</param>
public record NextYearGradeDto(int Grade, int? Seats, int Staying, int Applied, int? Left);

/// <param name="Rejected">Rad qilingan: ro'yxatda ko'rinadi, joy egallamaydi.</param>
public record NextYearLeadDto(
    string Id, string FullName, string BirthDate, string ParentFullName, string ParentPhone,
    int TargetGrade, string? Note, string StageTitle, bool Rejected);

/// <param name="FirstGradeSeatsPlanned">false — 1-sinf joyi hozirgi 1-sinflar sig'imidan olingan.</param>
/// <param name="LeadsWithoutYear">Yili belgilanmagan lidlar soni.</param>
public record NextYearIntakeDto(
    string CurrentYear, string NextYear, bool FirstGradeSeatsPlanned, int LeadsWithoutYear,
    IReadOnlyList<NextYearGradeDto> Grades, IReadOnlyList<NextYearLeadDto> Leads);

public record FirstGradeSeatsRequest(int Seats);
