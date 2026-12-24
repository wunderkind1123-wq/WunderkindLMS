namespace SchoolLms.Application.Dtos;

// Rahbariyat kuzatuvi (docs/modules/teacher-observations.md). camelCase over the wire,
// dates "yyyy-MM-dd", time "HH:mm".

/// <summary>One category of the catalog.</summary>
public record TeacherObservationCategoryDto(string Key, string Label, string Kind);

/// <param name="HasPhoto">A photo is attached — fetched through <c>GET {id}/photo</c> (never a public URL).</param>
/// <param name="CanEdit">The caller may change or delete it: its author, an admin or a superadmin.</param>
public record TeacherObservationDto(
    Guid Id, string TeacherId, string TeacherName, string ObservedOn, string? ObservedTime,
    string Category, string CategoryLabel, string Kind, string? Place, string? Note, bool HasPhoto,
    string AuthorName, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, bool CanEdit);

/// <summary>Per-teacher counts for the overview page.</summary>
public record TeacherObservationTeacherSummaryDto(
    string TeacherId, string TeacherName, int Total, int Negative, int Positive, string LastObservedOn);

/// <param name="Truncated">More rows match than <see cref="Items"/> holds — narrow the period.</param>
public record TeacherObservationListDto(
    List<TeacherObservationDto> Items, List<TeacherObservationTeacherSummaryDto> Teachers, int Total, bool Truncated);
