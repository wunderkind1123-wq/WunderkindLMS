using Microsoft.EntityFrameworkCore;
using SchoolLms.Domain;

namespace SchoolLms.Infrastructure.Data;

/// <summary>
/// Moliya (billing) jadvallarining EF konfiguratsiyasi — SPEC §3.7 va §4. Vazifa: P1-04.
///
/// <para>
/// <b>Nega alohida fayl?</b> <see cref="AppDbContext.OnModelCreating"/> ga solingan 150 qator
/// konfiguratsiya Faza 1.C dagi beshta parallel agent uchun yana bitta konflikt maydoni
/// bo'lardi — <c>Billing.cs</c> ni <c>Entities.cs</c> dan ajratish sababi bilan aynan bir xil
/// sabab. <see cref="AppDbContext"/> da faqat bitta chaqiruv qoladi.
/// </para>
///
/// <para>
/// <b>Nega check constraint'lar EF modelida, xom SQL'da emas?</b> Modeldagi constraint
/// snapshot'ga tushadi, ya'ni kelgusi <c>--autogenerate</c> uni "ortiqcha" deb hisoblab
/// DROP qilmaydi. Xom SQL bilan qo'shilgan constraint EF uchun ko'rinmas bo'ladi va
/// keyingi migratsiyada jimgina yo'qolishi mumkin. Faqat EF UMUMAN ifodalay olmaydigan
/// narsalar (allocation trigger'i, GRANT/REVOKE) migratsiyadagi xom SQL'da qoladi —
/// <c>Migrations/Sql/billing_guards.sql</c>.
/// </para>
/// </summary>
internal static class BillingModel
{
    public static void Apply(ModelBuilder b)
    {
        ConfigureFeeCategories(b);
        ConfigureSubscriptionPlans(b);
        ConfigureSubscriptions(b);
        ConfigureDiscountTypes(b);
        ConfigureDiscounts(b);
        ConfigureInvoices(b);
        ConfigureInvoiceAdjustments(b);
        ConfigureWithdrawals(b);
        ConfigurePayments(b);
        ConfigureAllocations(b);
        ConfigureCashShifts(b);
        ConfigureExpenses(b);
        ConfigureLedger(b);
        ConfigureSettings(b);
    }

    private static void ConfigureFeeCategories(ModelBuilder b)
    {
        b.Entity<FeeCategory>(e =>
        {
            e.HasKey(x => x.Id);
            // Kod — mashina kaliti (accrual va hisobotlar shunga tayanadi), shuning uchun unikal.
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.MonthlyAmount).HasPrecision(14, 2);
        });
    }

    private static void ConfigureSubscriptions(ModelBuilder b)
    {
        b.Entity<StudentSubscription>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.MonthlyAmount).HasPrecision(14, 2);

            // O'quvchi o'chirilsa obunasi ham ketadi — obuna "kelajakda nima hisoblanadi"
            // degani, tarix emas. Tarix `invoices` da qoladi va u RESTRICT.
            e.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<FeeCategory>().WithMany().HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            // An abonement with students is archived, never deleted.
            e.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(x => x.PlanId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.PlanId);

            // Accrual har oy "shu o'quvchining shu toifadagi faol obunasi" ni qidiradi.
            e.HasIndex(x => new { x.StudentId, x.CategoryId, x.StartsOn });

            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_student_subscriptions_amount", "monthly_amount >= 0");
                t.HasCheckConstraint("ck_student_subscriptions_period", "ends_on is null or ends_on >= starts_on");
                // Hisob obuna boshlanishidan OLDIN boshlanmaydi (StudentSubscription.AccrueFrom).
                t.HasCheckConstraint("ck_student_subscriptions_accrue_from", "accrue_from is null or accrue_from >= starts_on");
            });
        });
    }

    private static void ConfigureSubscriptionPlans(ModelBuilder b)
    {
        b.Entity<SubscriptionPlan>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(160);
            e.Property(x => x.MonthlyAmount).HasPrecision(14, 2);
            e.HasOne<FeeCategory>().WithMany().HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            // Two ACTIVE abonements with one name would be indistinguishable in the picker.
            e.HasIndex(x => x.Name).IsUnique().HasFilter("is_active");
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_subscription_plans_amount", "monthly_amount >= 0");
                t.HasCheckConstraint("ck_subscription_plans_days_per_week", "days_per_week is null or days_per_week between 1 and 7");
            });
        });
    }

    private static void ConfigureDiscountTypes(ModelBuilder b)
    {
        b.Entity<DiscountType>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.Percent).HasPrecision(5, 2);
            e.Property(x => x.Amount).HasPrecision(14, 2);
            e.HasOne<FeeCategory>().WithMany().HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.Name).IsUnique().HasFilter("is_active");
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_discount_types_percent", "percent >= 0 and percent <= 100");
                t.HasCheckConstraint("ck_discount_types_amount", "amount >= 0");
                t.HasCheckConstraint("ck_discount_types_nonzero", "percent > 0 or amount > 0");
            });
        });
    }

    private static void ConfigureInvoiceAdjustments(ModelBuilder b)
    {
        b.Entity<InvoiceAdjustment>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Kind).HasMaxLength(16);
            e.Property(x => x.Amount).HasPrecision(14, 2);
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasOne<Invoice>().WithMany().HasForeignKey(x => x.InvoiceId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Discount>().WithMany().HasForeignKey(x => x.DiscountId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.InvoiceId);
            e.HasIndex(x => x.GroupId);
            // A row is cancelled at most once.
            e.HasOne<InvoiceAdjustment>().WithMany().HasForeignKey(x => x.ReversalOf)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.ReversalOf).IsUnique();
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_invoice_adjustments_amount", "amount > 0");
                t.HasCheckConstraint("ck_invoice_adjustments_kind", "kind in ('sick','discount','withdrawal','late_start','discount_undo')");
                t.HasCheckConstraint("ck_invoice_adjustments_days", "sick_days is null or sick_days > 0");
            });
        });
    }

    private static void ConfigureWithdrawals(ModelBuilder b)
    {
        b.Entity<StudentWithdrawal>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Note).HasMaxLength(500);
            e.Property(x => x.WrittenOff).HasPrecision(14, 2);
            e.Property(x => x.Released).HasPrecision(14, 2);
            e.Property(x => x.Details).HasColumnType("jsonb");
            e.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.StudentId);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_student_withdrawals_amounts", "written_off >= 0 and released >= 0");
                t.HasCheckConstraint("ck_student_withdrawals_cancel",
                    "(cancelled_at is null) = (cancelled_by is null)");
            });
        });
    }

    private static void ConfigureDiscounts(ModelBuilder b)
    {
        b.Entity<Discount>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Percent).HasPrecision(5, 2);
            e.Property(x => x.Amount).HasPrecision(14, 2);

            e.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<FeeCategory>().WithMany().HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ApprovedBy)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<DiscountType>().WithMany().HasForeignKey(x => x.DiscountTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.DiscountTypeId);

            // Accrual: "shu o'quvchining TASDIQLANGAN chegirmalari" — eng issiq so'rov.
            e.HasIndex(x => new { x.StudentId, x.Status });
            // Admin UI dagi "tasdiq kutayotganlar" navbati.
            e.HasIndex(x => x.Status);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_discounts_percent", "percent >= 0 and percent <= 100");
                t.HasCheckConstraint("ck_discounts_amount", "amount >= 0");
                t.HasCheckConstraint("ck_discounts_period", "ends_on is null or ends_on >= starts_on");
                t.HasCheckConstraint("ck_discounts_status", "status in ('pending','approved','rejected','deleted')");
                // SPEC §4.5 — ikki qavatli nazorat. Ilova tekshiruvi chetlab o'tilsa ham baza to'xtatadi.
                t.HasCheckConstraint("ck_discounts_approver_differs", "approved_by is null or approved_by <> created_by");
                // Mijoz javobi (SPEC §8.1 Q5): tasdiqlangan chegirma TASDIQLOVCHISIZ bo'la olmaydi.
                // ... except a catalog discount (billing-plans.md §8): approved at birth, no approver.
                t.HasCheckConstraint("ck_discounts_approved_has_approver",
                    "status <> 'approved' or approved_by is not null or discount_type_id is not null");
            });
        });
    }

    private static void ConfigureInvoices(ModelBuilder b)
    {
        b.Entity<Invoice>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(14, 2);
            e.Property(x => x.Discount).HasPrecision(14, 2);
            // "Oyni butunlay o'chirish" (2026-10-07) — only a void row can be removed.
            e.Property(x => x.RemoveReason).HasMaxLength(500);
            e.ToTable(t => t.HasCheckConstraint("ck_invoices_removed_is_void", "removed_at is null or status = 'void'"));

            // Hisob-faktura — moliyaviy tarix. O'quvchi qatori bilan birga o'chib ketmasin.
            e.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<FeeCategory>().WithMany().HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            // Accrual idempotentligi SHU indeksga tayanadi: bir oy ikki marta hisoblanmaydi. Void qator
            // tarix — u yangi abonement bilan qayta yozilgan oyga to'sqinlik qilmaydi (§10.3); void'ning
            // o'zi kuchda qolishini hisoblash `voided_at` bo'yicha tekshiradi.
            e.HasIndex(x => new { x.StudentId, x.CategoryId, x.PeriodMonth }).IsUnique()
                .HasFilter("status <> 'void'");
            // Qarzdorlar hisoboti: ochiq/qisman to'langanlar, muddati bo'yicha.
            e.HasIndex(x => new { x.Status, x.DueOn });
            e.HasIndex(x => x.PeriodMonth);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_invoices_amount", "amount >= 0");
                t.HasCheckConstraint("ck_invoices_discount", "discount >= 0 and discount <= amount");
                t.HasCheckConstraint("ck_invoices_status", "status in ('open','partial','paid','void')");
                // period_month DOIM oyning birinchi kuni — aks holda unikal indeks bir oyni
                // ikkiga bo'lib yuborardi (01 va 15 — bir xil oy, ikki xil qator).
                t.HasCheckConstraint("ck_invoices_period_first_day", "extract(day from period_month) = 1");
            });
        });
    }

    private static void ConfigurePayments(ModelBuilder b)
    {
        b.Entity<Payment>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(14, 2);

            e.HasOne<Student>().WithMany().HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<CashShift>().WithMany().HasForeignKey(x => x.CashShiftId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CashierId)
                .OnDelete(DeleteBehavior.Restrict);
            // Storno — o'ziga havola.
            e.HasOne<Payment>().WithMany().HasForeignKey(x => x.ReversalOf)
                .OnDelete(DeleteBehavior.Restrict);

            // SPEC §4.2 — smena ichida chek raqami uzluksiz va takrorlanmas.
            e.HasIndex(x => new { x.CashShiftId, x.ReceiptNo }).IsUnique();
            // Bitta to'lovni IKKI marta storno qilib bo'lmaydi — pulni ikki marta
            // "qaytarib" hisobotni bo'yashning eng oson yo'li shu edi.
            e.HasIndex(x => x.ReversalOf).IsUnique().HasFilter("reversal_of is not null");
            // O'quvchi kartochkasidagi to'lovlar tarixi.
            e.HasIndex(x => new { x.StudentId, x.ReceivedAt });
            // Z-hisobot: smena/kassir kesimi.
            e.HasIndex(x => new { x.CashierId, x.ReceivedAt });
            // Chek QR kaliti — ilova o'zi beradi; SQL bilan kiritilgan qatorlar (import) uchun baza sukuti.
            e.Property(x => x.ReceiptToken).HasDefaultValueSql("replace(gen_random_uuid()::text, '-', '')");
            e.HasIndex(x => x.ReceiptToken).IsUnique();

            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_payments_amount", "amount > 0");
                // Mijoz javobi (SPEC §8.1 Q13): to'rtta YORLIQ. Provayder integratsiyasi YO'Q.
                t.HasCheckConstraint("ck_payments_method", "method in ('cash','card','transfer','online')");
                t.HasCheckConstraint("ck_payments_receipt_no", "receipt_no > 0");
                t.HasCheckConstraint("ck_payments_reversal_not_self", "reversal_of is null or reversal_of <> id");
            });
        });
    }

    private static void ConfigureAllocations(ModelBuilder b)
    {
        b.Entity<PaymentAllocation>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(14, 2);

            // RESTRICT ikkalasida ham — TASKS.md P1-04 qabul mezoni. CASCADE bo'lsa
            // to'lovni o'chirish taqsimotni ham olib ketardi; bizda esa hech narsa
            // o'chmaydi, shuning uchun "o'chirishga urinish" baland xato berishi kerak.
            e.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Invoice>().WithMany().HasForeignKey(x => x.InvoiceId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => x.PaymentId);
            // Hisob-faktura qoldig'i: Σ allocations — qarz hisobidagi eng issiq so'rov.
            e.HasIndex(x => x.InvoiceId);

            e.Property(x => x.Kind).HasMaxLength(16).HasDefaultValue(PaymentAllocationKind.Normal);
            e.HasOne<StudentWithdrawal>().WithMany().HasForeignKey(x => x.WithdrawalId)
                .OnDelete(DeleteBehavior.Restrict);
            // Oddiy taqsimot musbat; bo'shatish (`release`) manfiy va doim amalga bog'langan: "chiqib ketdi"
            // yoki "Oylarni o'chirish" — to'lov balansga (billing-plans.md §10.5).
            e.HasIndex(x => x.RemovalGroupId).HasFilter("removal_group_id is not null");
            e.ToTable(t => t.HasCheckConstraint("ck_payment_allocations_amount",
                "(kind = 'normal' and amount > 0) or (kind = 'release' and amount < 0 "
                + "and (withdrawal_id is not null or removal_group_id is not null))"));
        });
    }

    private static void ConfigureCashShifts(ModelBuilder b)
    {
        b.Entity<CashShift>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.OpeningFloat).HasPrecision(14, 2);
            e.Property(x => x.ExpectedCash).HasPrecision(14, 2);
            e.Property(x => x.CountedCash).HasPrecision(14, 2);

            // SPEC §4.2: nomuvofiqlikni ILOVA HISOBLAMAYDI va YOZMAYDI — baza hisoblaydi.
            // `stored` generated column'ga INSERT/UPDATE qilib bo'lmaydi, ya'ni smena
            // yopilgandan keyin uni "to'g'rilash" imkonsiz.
            e.Property(x => x.Variance)
                .HasColumnType("numeric(14,2)")
                .HasComputedColumnSql("counted_cash - expected_cash", stored: true);

            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CashierId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ClosedBy)
                .OnDelete(DeleteBehavior.Restrict);

            // SPEC §4.2: "kassir ochiq smenasi ustiga ikkinchisini ocha olmaydi" —
            // ilova tekshiruvi emas, BAZA kafolati (qisman unikal indeks).
            e.HasIndex(x => x.CashierId).IsUnique().HasFilter("status = 'open'")
                .HasDatabaseName("ux_cash_shifts_one_open_per_cashier");
            e.HasIndex(x => x.OpenedAt);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_cash_shifts_status", "status in ('open','closed')");
                t.HasCheckConstraint("ck_cash_shifts_opening_float", "opening_float >= 0");
                t.HasCheckConstraint("ck_cash_shifts_closed_at", "closed_at is null or closed_at >= opened_at");
                // SPEC §4.2: smenani SANALGAN naqdsiz yopib bo'lmaydi.
                t.HasCheckConstraint("ck_cash_shifts_close_requires_count",
                    "status <> 'closed' or (closed_at is not null and counted_cash is not null and expected_cash is not null)");
            });
        });
    }

    private static void ConfigureExpenses(ModelBuilder b)
    {
        b.Entity<Expense>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Amount).HasPrecision(14, 2);

            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ApprovedBy)
                .OnDelete(DeleteBehavior.Restrict);

            // P1-21: maosh chiqimi qaysi o'qituvchiga tegishli. RESTRICT —
            // to'langan maosh moliyaviy tarix, o'qituvchi qatori bilan birga
            // o'chib ketmasin (arxivlash bor, o'chirish bu yerda to'xtaydi).
            e.HasOne<Teacher>().WithMany().HasForeignKey(x => x.TeacherId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => x.OnDate);
            e.HasIndex(x => new { x.Category, x.OnDate });
            // Maosh hisoboti: "shu o'qituvchi shu davrda qancha oldi".
            e.HasIndex(x => new { x.TeacherId, x.OnDate });

            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_expenses_amount", "amount > 0");
                // SPEC §4.5 — chiqimda ham ikki qavatli nazorat.
                t.HasCheckConstraint("ck_expenses_approver_differs", "approved_by is null or approved_by <> created_by");
                // O'qituvchi faqat maosh chiqimida ko'rsatiladi: boshqa toifada
                // to'ldirilgan `teacher_id` maosh hisobotini jimgina buzardi.
                t.HasCheckConstraint("ck_expenses_teacher_only_salary",
                    "teacher_id is null or category = 'salary'");
            });
        });
    }

    private static void ConfigureLedger(ModelBuilder b)
    {
        b.Entity<LedgerEntry>(e =>
        {
            e.HasKey(x => x.Id);
            // bigint identity — ilova qiymat bermaydi, baza beradi (tartib buzilmaydi).
            e.Property(x => x.Id).UseIdentityByDefaultColumn();
            e.Property(x => x.Amount).HasPrecision(14, 2);

            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<LedgerEntry>().WithMany().HasForeignKey(x => x.ReversalOf)
                .OnDelete(DeleteBehavior.Restrict);

            // SPEC §3.7 dagi nom AYNAN saqlangan — hisobot so'rovlari va EXPLAIN
            // chiqishi hujjat bilan bir xil o'qilsin.
            e.HasIndex(x => new { x.EntryDate, x.Account })
                .HasDatabaseName("ledger_entries_date_account");
            // "Shu to'lovning yozuvlari" — storno va tekshiruv uchun.
            e.HasIndex(x => new { x.RefType, x.RefId });

            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_ledger_entries_amount", "amount > 0");
                t.HasCheckConstraint("ck_ledger_entries_direction", "direction in ('debit','credit')");
                t.HasCheckConstraint("ck_ledger_entries_reversal_not_self", "reversal_of is null or reversal_of <> id");
            });
        });
    }

    private static void ConfigureSettings(ModelBuilder b)
    {
        b.Entity<BillingSettings>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UpdatedBy)
                .OnDelete(DeleteBehavior.Restrict);

            // Pul — `numeric(14,2)`, qolgan hamma moliya ustuni kabi.
            // `HasDefaultValue` bazaga ham sukut qiymat yozadi: qo'lda INSERT
            // qilingan sozlama qatori ham himoyalangan chegara bilan keladi.
            // TUZOQ: sukut qiymat ustunni `ValueGeneratedOnAdd` qiladi, ya'ni
            // INSERT paytida 0 (CLR sukuti) yuborilsa EF uni TASHLAB ketadi va
            // bazadagi 5 000 000 qo'llanadi. UPDATE'ga bu tegishli emas, ilova
            // esa bu qatorni faqat migratsiya SQL'ida yaratadi.
            e.Property(x => x.ReceiptCopies).HasDefaultValue(1);
            e.Property(x => x.ExpenseApprovalThreshold).HasPrecision(14, 2)
                .HasDefaultValue(5_000_000m);

            e.ToTable(t =>
            {
                // 28 — har oyda mavjud bo'lgan eng katta kun. 30/31 qo'yilsa fevralda
                // muddat "yo'q kun" ga tushib qolardi.
                t.HasCheckConstraint("ck_billing_settings_due_day", "payment_due_day between 1 and 28");
                t.HasCheckConstraint("ck_billing_settings_overdue_day", "overdue_after_day between 1 and 28");
                t.HasCheckConstraint("ck_billing_settings_order", "overdue_after_day >= payment_due_day");
                // Manfiy chegara "hamma chiqim tasdiq talab qiladi" degani emas,
                // ma'nosiz qiymat. Nol esa TO'G'RI va foydali: har qanday chiqim
                // ikkinchi imzo talab qiladi (eng qattiq rejim).
                t.HasCheckConstraint("ck_billing_settings_receipt_copies", "receipt_copies between 1 and 2");
                t.HasCheckConstraint("ck_billing_settings_expense_threshold",
                    "expense_approval_threshold >= 0");
            });
        });
    }
}
