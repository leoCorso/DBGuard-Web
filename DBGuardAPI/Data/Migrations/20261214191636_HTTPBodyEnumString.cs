using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DBGuardAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class HTTPBodyEnumString : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE notification_transactions
                ALTER COLUMN body_type TYPE text
                USING CASE body_type
                    WHEN 0 THEN 'FormData'
                    WHEN 1 THEN 'FormURLEncoded'
                    WHEN 2 THEN 'Raw'
                END;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE guard_notifications
                ALTER COLUMN body_type TYPE text
                USING CASE body_type
                    WHEN 0 THEN 'FormData'
                    WHEN 1 THEN 'FormURLEncoded'
                    WHEN 2 THEN 'Raw'
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE notification_transactions
                ALTER COLUMN body_type TYPE integer
                USING CASE body_type
                    WHEN 'FormData' THEN 0
                    WHEN 'FormURLEncoded' THEN 1
                    WHEN 'Raw' THEN 2
                END;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE guard_notifications
                ALTER COLUMN body_type TYPE integer
                USING CASE body_type
                    WHEN 'FormData' THEN 0
                    WHEN 'FormURLEncoded' THEN 1
                    WHEN 'Raw' THEN 2
                END;
                """);
        }
    }
}
