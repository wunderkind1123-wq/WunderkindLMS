# Track (yo'nalish) groups work like classes — 2026-09-26

Client (Uzbek, 2026-09-26): grades 1–8 study as classes. Grades 9, 10, 11 are still assigned to a
class (9-A …) but study **all** their lessons in **track groups** ("yo'nalish guruhlari": Aniq
fanlar, Filologiya, Ijtimoiy, Iqtisodiyot, Tabiiy fanlar). Creating track groups already works
(`study_groups.is_track`). What is missing: a track group must behave like a class in the
timetable, attendance and journal. Confirmed answers:

1. **All** lessons of grades 9–11 are in track groups. Their home classes (9-A …) keep existing for
   documents, finance, contracts, reports — but in timetable / attendance / journal pickers and
   lists they are replaced by the track groups.
2. **Journal too**: grades and lesson attendance are kept per track group lesson.
3. Timetables are entered through the existing "Dars jadvali yaratish" screen (track groups must be
   selectable there). No Excel upload feature. (The client will send the current track timetables
   as Excel; they will be entered separately — not part of this build.)
4. **A track group has no single subject.** The "one subject per group" rule is only for ordinary
   groups (e.g. English split groups). A track group teaches many subjects; each lesson carries its
   own subject.

## Current state (read before designing)
- `StudyGroup` (SchoolLms.Domain/StudyGroups.cs): `SubjectId` required, `(id, subject_id)` is the
  target of a composite FK from `study_group_members` ("a pupil is in one group per subject").
  `IsTrack` exists; used today only by boarding (evening/dorm) attendance.
- `ScheduleLesson.OwnerKind` = `class` | `group`: group-owned lessons store the group id in
  `class_id`. Journal, lesson attendance, week assignments, schedule utils, analytics etc. already
  understand group owners (`LessonRoster`, `owner.IsGroup`), but everything is behind the cut-over
  switch `school_meta.group_lessons_enabled` (prod: **false**; prod has 5 active groups, all tracks).
- Frontend: `api/services/groupLessons.ts` (switch), schedule pages (`SchedulePage`,
  `ClassScheduleViewPage`, `MasterScheduleGrid`, `TeacherSchedulePage`), `classes/ScheduleBoard.tsx`,
  `LessonSlotModal.tsx`, journal service already pass `ownerKind`.
- Admin daily attendance marking: `DailyAttendanceService` + `pages/admin/attendance/DailyMarkingPage.tsx`
  — class-only today (`e.OwnerKind == LessonOwnerKind.Class`).

## Required behaviour
- **Subject optional for track groups:** schema + service + form. Ordinary groups keep the
  one-subject rule unchanged. A pupil may be in at most one active track group. Keep existing
  data valid (the 5 prod track groups currently carry an arbitrary subject — it may stay or be
  cleared by the migration; do not lose members).
- **Track groups are lesson owners independent of the global switch** — i.e. group-owned lessons of
  a *track* group work even when `group_lessons_enabled = false` (ordinary groups keep obeying the
  switch). Document the rule where `GroupLessonsEnabledAsync` is checked.
- **Ordering / replacement rule used everywhere a class list is shown for timetable, attendance and
  journal:** classes of grades that feed a track group (via `study_group_classes` of an active track
  group) are hidden; the list is: ordinary classes by grade/name (1–8), then active track groups by
  name. Class list page (O'quv bo'limi → Sinflar) keeps all classes and shows the track groups at the
  end as a separate block linking to the group.
- **Screens:** Dars jadvali (view, all classes then track groups), O'qituvchi jadvali (group lessons
  shown with the group name), Dars jadvali yaratish (track groups selectable as owners, conflict
  checks keep working — a teacher / room / pupil clash across a class and a track group is a clash),
  Davomat belgilash (DailyMarkingPage: track groups in the list, marking by the group roster, "Barcha
  darslar" mode too), Kunlik davomat / analytics lists, Jurnal (admin + teacher panel + Mini App
  teacher panel if it lists classes), pupil timetable (portal/Mini App) shows the track lessons.
- Everything role/permission-wise as today (AdminPerm sections unchanged); `ViewAccessSweepTests`
  stays green.

## Verification
- Backend tests for: subject-optional track group create/update; one-track-per-pupil; track lessons
  visible with switch off, ordinary group lessons hidden with switch off; daily attendance list order
  and marking a track lesson; journal on a track lesson; the class-hiding rule; migration up/down.
- Full suite green; client `tsc -b`, eslint on changed files, `vite build` green.

## Gamification and block tests by track — 2026-10-30

Client (Uzbek, 2026-10-30): pupils of grades 9–11 study by track, mixed across grades; points and
monthly block tests must work per track too. Decisions: **one block test per track** (each track has
its own subjects and per-subject points), home classes (9-A …) stay for documents.

- **Ballar nazorati:** each row carries `trackName` (the pupil's active track group); the class filter
  also lists the tracks ("Yo'nalishlar"), the Excel export has a "Yo'nalish" column.
- **Whole-group points:** `POST /api/admin/discipline/points/class` accepts a track group id in
  `classId` — points go to its active, non-archived members. Ordinary groups → 404. Button
  "Yo'nalishga ball qo'yish" on the track rows of O'quv bo'limi → Sinflar. Teachers already reach
  track pupils through their lessons (`TeacherReachesAsync` → group membership).
- **Block test participants:** `POST /api/admin/exams/{id}/participants` takes `groupIds` (track groups
  only, else 404 `group_not_found`); the exam form lists the tracks after the classes. The class
  snapshot stays the pupil's home class.
- **Results:** rows carry `trackName` — the track the pupil was a member of **on the exam date**
  (dated membership), else the current one; `groupId` filter (pupils who ever were in that track);
  Excel column "Yo'nalish". Shared helper: `TrackMembership` (Application/Services).
- No migration. Tests: `TrackGamificationExamTests`.

## DTM-shaped block tests and certificate credit — 2026-10-31

Client: *"yo'nalishlar xuddi DTM imtixonidek test topshirishadi … 1-blok 3,1 / 2-blok 2,1 / 3-4-5 bloklar
1,1 ball … umumiy 189 ball … Sertifikati bor o'quvchilar sertifikat olgan fanidan imtixondan ozod
qilinadi va sertifikat natijasiga teng ball avtomatik qo'shib beriladi."*

- **Section = questions × points per correct answer.** A manual section with `question_count` and
  `points_per_correct` gets their product as its ceiling (30 × 3.1 = 93). Without them — a plain
  ceiling, as before.
- **"DTM shabloni (189 ball)"** in the form fills five blocks: block 1 30 × 3.1, block 2 30 × 2.1 (the
  track's subjects — picked by hand), blocks 3–5 10 × 1.1 (native language, maths, history — matched by
  name). One test per track; only blocks 1–2 differ.
- **Entry:** a DTM cell takes the **number of correct answers**; the server computes the points and
  keeps `exam_section_scores.correct_count`. The Excel import still takes points.
- **Certificate credit:** `certificate_types.exam_credits` — a "level=percent" table (`A+=100; A=93.3`),
  or for a scored type "minimum score=percent" (`7=100; 6.5=90`, the highest threshold reached). A pupil
  holding a certificate in the section's subject that is valid on the exam day (issued ≤ day ≤ expiry)
  gets a locked cell worth `ceiling × percent`; `exam_section_scores.certificate_id` records which
  document. The credit is written when the row is saved (grid or import); a value sent for that cell is
  ignored. Results show such a subject in violet with the certificate name.
- Migration `ExamDtmCertificateCredits`. Tests: `ExamDtmCreditTests`.

## One subject in two blocks, teachers enter block results — 2026-11-03

Client: *"birinchi blokga tarix bo'ladigan bo'lsa, u uchinchi blokga ham tushishi mumkin … asosiy blok uchun
3.1, majburiy blok uchun 1.1 … natijalarni o'qituvchi profilida ham to'g'rilash kerak … har bitta yo'nalishga
kiradigan o'qituvchiga o'zi kiradigan yo'nalishidagi o'quvchilar ro'yxati chiqishi kerak."*

- **A subject may repeat with another weight** (block tests only): unique index is now
  `ux_exam_sections_exam_subject_weight` on `(exam_id, subject_id, points_per_correct)`, `NULLS NOT DISTINCT`
  so a section without a weight still appears once per subject. Same subject + same weight, or a repeat
  without a weight, is refused. Admission exams keep one section per subject.
- **A certificate exempts both blocks of its subject** — credits are per section, each `ceiling × percent`.
- **Teacher entry:** `GET /api/teacher/block-exams` (one row per exam × owner), `GET …/{id}/entry?ownerId=`,
  `POST …/{id}/entry` `{ ownerId, rows }`; screens in the Mini App ("Bugun" card) and the teacher PWA (home).
  Rules in `TeacherBlockExamService`:
  - scope comes from the timetable (`TeacherOwnerAccess.PairsAsync`) — no permission key, a lesson assigned is
    the grant, a lesson removed takes it away. Usually a track group; a class added to the exam works the same;
  - columns are the teacher's subjects' blocks, rows the participants of that owner: member of the track on the
    exam day or now; for a class, the class snapshot. Other subjects and the total are not sent;
  - only published and closed exams: a first score freezes the sections, so a draft stays the admin's;
  - "Kelmadi" stays with the admin — it clears the pupil's scores in every subject. A row the admin marked absent
    is locked for the teacher;
  - two teachers of one subject in one track share its blocks: a lesson does not say which block it teaches.
- **The admin grid and Excel import stay** (client's choice, 2026-11-03) for corrections and absences.
- `ExamService.SaveEntryAsync` now runs under a per-exam advisory lock: teachers save one exam concurrently, and
  each save recomputes the pupil's total from the stored cells.
- Migration `ExamSectionSubjectWeight`. Tests: `TeacherBlockExamTests`.

## Katta va kichik guruh, eski jadvalni o'chirish — 2026-11-06

Client: *"bitta fan uchun ikkita o'qituvchi kirishi mumkin … yo'nalishlarda baz guruhlar ikkiga bo'lingan holda
katta guruh va kichik guruh … katta guruhga boshqa o'qituvchi, kichik guruhga boshqa o'qituvchi … eski dars
jadvallarini o'chirib, yangisini qo'shish imkoni bo'lsin."*

- **A track lesson splits like a class lesson.** `LessonOwner.HasHalves` (= class or track) replaces the old
  "groups never split" checks: a track cell may hold two lessons, `sub_group` 1 = **katta guruh**, 2 = **kichik
  guruh**, each with its own subject and teacher. Ordinary (subject) groups still never split.
- **The half is the pupil's `students.sub_group`.** A grade 9–11 pupil studies only in their track (the home class
  has no lessons), so the existing per-pupil half serves as the track half — roster, journal, lesson notes, daily
  attendance, homework, teacher's half (`TeacherOwnerAccess.SubGroupAsync`), pupil timetable and subject progress
  all use the same `0 || == student.SubGroup` rule they use for classes. One partition per track, not per subject.
- **Assigning halves:** O'quv bo'limi → Sinflar → track row → "Katta / kichik guruh" — the class "Guruhlar" modal and
  `GET/PUT /api/admin/classes/{id}/groups` (+ `auto-split`) now accept a track id. Lock: a class locks on any journal
  entry; a track only on a journal entry of a split lesson (`sub_group <> 0`), so tracks can be split mid-year.
- **Schedule editor:** the cell modal of a track shows "Butun yo'nalish" / "Katta / kichik guruh"; board badges read
  "Katta"/"Kichik". Admin journal shows the half filter for tracks.
- **Deleting an old timetable:** `DELETE …/schedule-templates/{id}` on a template used in past weeks no longer returns
  409 — it sets `schedule_templates.is_archived`, releases the current and upcoming weeks
  (`LiveScheduleEdit.ReleaseUpcomingWeeksAsync`), and keeps past weeks pointing at it (journal, attendance, salary
  history intact). Unused templates are still deleted outright. Archived templates are hidden from the template list,
  the week picker and the master grid; the auto-saved "… gacha" versions can now be deleted the same way.
- Migration `ScheduleTemplateArchive`. Tests: `TrackGroupsAsClassesTests` §7–8.

## Sertifikat yoki test natijasi — 2026-12-23

Client: *"o'quvchi test yechgan fanidan sertifikati mavjud bo'lsa, o'qituvchi shu sertifikat balini
qoldirishi yoki test natijasi bo'yicha natijani kiritishi mumkin bo'lsin"* (example: the B1 certificate
gives less than the pupil's block-test score in English).

- A credited cell is no longer locked for the teacher. The PWA and the Mini App show a two-way switch
  "Sertifikat · N" / "Test natijasi"; in test mode the teacher types correct answers and sees the
  block-weighted points (3.1 / 2.1 / 1.1 × correct) next to the certificate's.
- Wire: `ExamEntrySaveScore.useCertificate` — `false` + `correct|points` stores the test (cell's
  `certificate_id` null), `true` alone goes back to the credit, absent keeps whatever is stored. The
  entry table reports the choice as `credits[sectionId].usesTest`.
- `ExamService.SaveEntryAsync` re-applies credits on every save **except** cells that already hold a
  test result, so saving another subject never undoes the teacher's choice.
- The admin grid treats a `usesTest` cell as an ordinary editable cell and sends `useCertificate: false`.
