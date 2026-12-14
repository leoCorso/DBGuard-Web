using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DBGuardAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class GuardOpEnumString : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE guards
                ALTER COLUMN trigger_operator TYPE text
                USING CASE trigger_operator
                    WHEN 0 THEN 'Equals'
                    WHEN 1 THEN 'NotEquals'
                    WHEN 2 THEN 'GreaterThan'
                    WHEN 3 THEN 'LessThan'
                    WHEN 4 THEN 'GreaterThanOrEqual'
                    WHEN 5 THEN 'LessThanOrEqual'
                END;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE guard_change_transactions
                ALTER COLUMN trigger_operator TYPE text
                USING CASE trigger_operator
                    WHEN 0 THEN 'Equals'
                    WHEN 1 THEN 'NotEquals'
                    WHEN 2 THEN 'GreaterThan'
                    WHEN 3 THEN 'LessThan'
                    WHEN 4 THEN 'GreaterThanOrEqual'
                    WHEN 5 THEN 'LessThanOrEqual'
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE guards
                ALTER COLUMN trigger_operator TYPE integer
                USING CASE trigger_operator
                    WHEN 'Equals' THEN 0
                    WHEN 'NotEquals' THEN 1
                    WHEN 'GreaterThan' THEN 2
                    WHEN 'LessThan' THEN 3
                    WHEN 'GreaterThanOrEqual' THEN 4
                    WHEN 'LessThanOrEqual' THEN 5
                END;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE guard_change_transactions
                ALTER COLUMN trigger_operator TYPE integer
                USING CASE trigger_operator
                    WHEN 'Equals' THEN 0
                    WHEN 'NotEquals' THEN 1
                    WHEN 'GreaterThan' THEN 2
                    WHEN 'LessThan' THEN 3
                    WHEN 'GreaterThanOrEqual' THEN 4
                    WHEN 'LessThanOrEqual' THEN 5
                END;
                """);
        }
    }
}
