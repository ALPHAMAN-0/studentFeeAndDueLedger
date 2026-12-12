using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ledger.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Hardening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A receipt sequence is 7 digits.
            migrationBuilder.Sql("ALTER TABLE payments ADD CONSTRAINT ck_payments_sequence CHECK (sequence BETWEEN 1 AND 9999999);");

            // The receipt counter only ever moves forward by one, and is never deleted: no number can be reused
            // or skipped, even by someone with direct database access.
            migrationBuilder.Sql("""
                CREATE FUNCTION branch_receipt_counter_forward_only() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_OP = 'DELETE' THEN
                        RAISE EXCEPTION 'Receipt counters cannot be deleted' USING ERRCODE = 'integrity_constraint_violation';
                    END IF;
                    IF NEW.branch_id <> OLD.branch_id OR NEW.last_sequence <> OLD.last_sequence + 1 THEN
                        RAISE EXCEPTION 'A receipt counter can only move forward by one' USING ERRCODE = 'integrity_constraint_violation';
                    END IF;
                    RETURN NEW;
                END;
                $$;
                """);
            migrationBuilder.Sql("""
                CREATE TRIGGER branch_receipt_counters_forward_only
                BEFORE UPDATE OR DELETE ON branch_receipt_counters
                FOR EACH ROW EXECUTE FUNCTION branch_receipt_counter_forward_only();
                """);

            // Student search matches part of a name or a mobile number (ILIKE '%x%'), which a b-tree cannot serve.
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS pg_trgm;");
            migrationBuilder.Sql("CREATE INDEX ix_students_name_trgm ON students USING gin (name gin_trgm_ops);");
            migrationBuilder.Sql("CREATE INDEX ix_students_mobile_trgm ON students USING gin (mobile gin_trgm_ops);");
            migrationBuilder.Sql("CREATE INDEX ix_students_admitted_at_id ON students (admitted_at DESC, id DESC);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_students_admitted_at_id;");
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_students_mobile_trgm;");
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_students_name_trgm;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS branch_receipt_counters_forward_only ON branch_receipt_counters;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS branch_receipt_counter_forward_only();");
            migrationBuilder.Sql("ALTER TABLE payments DROP CONSTRAINT IF EXISTS ck_payments_sequence;");
        }
    }
}
