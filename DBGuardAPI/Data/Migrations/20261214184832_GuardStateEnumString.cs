using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DBGuardAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class GuardStateEnumString : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE guards
                ALTER COLUMN guard_state TYPE text
                USING CASE guard_state
                    WHEN 0 THEN 'Triggered'
                    WHEN 1 THEN 'Error'
                    WHEN 2 THEN 'Clear'
                    WHEN 3 THEN 'Unknown'
                END;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE guard_change_transactions
                ALTER COLUMN guard_state TYPE text
                USING CASE guard_state
                    WHEN 0 THEN 'Triggered'
                    WHEN 1 THEN 'Error'
                    WHEN 2 THEN 'Clear'
                    WHEN 3 THEN 'Unknown'
                END;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE guard_change_transactions
                ALTER COLUMN previous_guard_state TYPE text
                USING CASE previous_guard_state
                    WHEN 0 THEN 'Triggered'
                    WHEN 1 THEN 'Error'
                    WHEN 2 THEN 'Clear'
                    WHEN 3 THEN 'Unknown'
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE guards
                ALTER COLUMN guard_state TYPE integer
                USING CASE guard_state
                    WHEN 'Triggered' THEN 0
                    WHEN 'Error' THEN 1
                    WHEN 'Clear' THEN 2
                    WHEN 'Unknown' THEN 3
                END;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE guard_change_transactions
                ALTER COLUMN guard_state TYPE integer
                USING CASE guard_state
                    WHEN 'Triggered' THEN 0
                    WHEN 'Error' THEN 1
                    WHEN 'Clear' THEN 2
                    WHEN 'Unknown' THEN 3
                END;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE guard_change_transactions
                ALTER COLUMN previous_guard_state TYPE integer
                USING CASE previous_guard_state
                    WHEN 'Triggered' THEN 0
                    WHEN 'Error' THEN 1
                    WHEN 'Clear' THEN 2
                    WHEN 'Unknown' THEN 3
                END;
                """);
        }
    }
}
