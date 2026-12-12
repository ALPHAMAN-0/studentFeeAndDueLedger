using Npgsql;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ledger.Api.Data;

public sealed class LedgerDbContext(DbContextOptions<LedgerDbContext> options) : DbContext(options)
{
    public DbSet<Branch> Branches => Set<Branch>();

    public DbSet<BranchReceiptCounter> BranchReceiptCounters => Set<BranchReceiptCounter>();

    public DbSet<StudyProgram> Programs => Set<StudyProgram>();

    public DbSet<Course> Courses => Set<Course>();

    public DbSet<Student> Students => Set<Student>();

    public DbSet<StudentCourse> StudentCourses => Set<StudentCourse>();

    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<PaymentReversal> PaymentReversals => Set<PaymentReversal>();

    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    public static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(WithLedgerDefaults(connectionString)).UseSnakeCaseNamingConvention();

    /// <summary>
    /// Turns GSS (Kerberos) encryption off unless the connection string asks for it. Npgsql otherwise tries it
    /// first, and in a slim container without libgssapi it logs an alarming (but harmless) error on every start.
    /// </summary>
    public static string WithLedgerDefaults(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        if (!connectionString.Contains("GSS", StringComparison.OrdinalIgnoreCase))
        {
            builder.GssEncryptionMode = GssEncryptionMode.Disable;
        }

        return builder.ConnectionString;
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Branch>(b =>
        {
            b.Property(x => x.Name).HasMaxLength(100);
            b.HasIndex(x => x.Code).IsUnique();
            b.ToTable(t => t.HasCheckConstraint("ck_branches_code", "code BETWEEN 101 AND 999"));
        });

        model.Entity<BranchReceiptCounter>(b =>
        {
            b.HasKey(x => x.BranchId);
            b.HasOne(x => x.Branch).WithOne().HasForeignKey<BranchReceiptCounter>(x => x.BranchId);
            b.ToTable(t => t.HasCheckConstraint("ck_branch_receipt_counters_last_sequence", "last_sequence BETWEEN 0 AND 9999999"));
        });

        model.Entity<StudyProgram>(b =>
        {
            b.Property(x => x.Name).HasMaxLength(200);
            b.HasMany(x => x.Courses).WithOne().HasForeignKey(x => x.ProgramId);
        });

        model.Entity<Course>(b =>
        {
            b.Property(x => x.Name).HasMaxLength(100);
            b.ToTable(t => t.HasCheckConstraint("ck_courses_fee", "fee BETWEEN 0 AND 10000000"));
        });

        model.Entity<Student>(b =>
        {
            b.Property(x => x.Name).HasMaxLength(100);
            b.Property(x => x.Mobile).HasMaxLength(11);
            b.Property(x => x.DiscountPercent).HasPrecision(5, 2);
            b.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId);
            b.HasOne(x => x.Program).WithMany().HasForeignKey(x => x.ProgramId);
            b.HasMany(x => x.Courses).WithOne().HasForeignKey(x => x.StudentId);
            b.HasIndex(x => x.AdmittedAt);
            b.HasIndex(x => new { x.BranchId, x.ProgramId });
            b.ToTable(t =>
            {
                t.HasCheckConstraint("ck_students_discount_percent", "discount_percent BETWEEN 0 AND 100");
                t.HasCheckConstraint("ck_students_totals", "total_discount BETWEEN 0 AND total_fee AND total_payable = total_fee - total_discount");

                // The database's own guard against overpayment, behind the row lock in the payment code.
                t.HasCheckConstraint("ck_students_total_paid", "total_paid BETWEEN 0 AND total_payable");
            });
        });

        model.Entity<StudentCourse>(b =>
        {
            b.HasKey(x => new { x.StudentId, x.CourseId });
            b.Property(x => x.Name).HasMaxLength(100);
            b.HasOne<Course>().WithMany().HasForeignKey(x => x.CourseId);
            b.ToTable(t => t.HasCheckConstraint("ck_student_courses_amounts", "discount BETWEEN 0 AND fee AND payable = fee - discount"));
        });

        model.Entity<Payment>(b =>
        {
            b.Property(x => x.ReceiptNo).HasMaxLength(10);
            b.HasIndex(x => x.ReceiptNo).IsUnique();
            b.HasIndex(x => new { x.BranchId, x.Sequence }).IsUnique();
            b.HasIndex(x => new { x.BranchId, x.ReceivedAt });
            b.HasIndex(x => x.StudentId);
            b.HasOne(x => x.Student).WithMany(x => x.Payments).HasForeignKey(x => x.StudentId);
            b.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId);
            b.HasOne(x => x.Reversal).WithOne(x => x.Payment).HasForeignKey<PaymentReversal>(x => x.PaymentId);
            b.ToTable(t => t.HasCheckConstraint("ck_payments_amount", "amount BETWEEN 1 AND 10000000"));
        });

        model.Entity<PaymentReversal>(b =>
        {
            b.Property(x => x.Reason).HasMaxLength(500);
            b.HasIndex(x => x.PaymentId).IsUnique();
            b.HasIndex(x => x.ReversedAt);
            b.HasOne(x => x.PerformedAtBranch).WithMany().HasForeignKey(x => x.PerformedAtBranchId);
        });

        model.Entity<IdempotencyRecord>(b =>
        {
            b.HasKey(x => x.Key);
            b.Property(x => x.Key).HasMaxLength(100);
            b.Property(x => x.RequestHash).HasMaxLength(64);
            b.HasIndex(x => x.CreatedAt);
        });

        // Nothing in the ledger is ever deleted, so no delete may cascade.
        foreach (var foreignKey in model.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
        {
            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}

/// <summary>Lets `dotnet ef` build the model without starting the app. It never connects.</summary>
public sealed class DesignTimeLedgerDbContextFactory : IDesignTimeDbContextFactory<LedgerDbContext>
{
    public LedgerDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<LedgerDbContext>();
        LedgerDbContext.Configure(options, "Host=localhost;Database=ledger;Username=ledger");
        return new LedgerDbContext(options.Options);
    }
}
