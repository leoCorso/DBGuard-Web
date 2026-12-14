using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DBGuardAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class NotificationTypeEnumString : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE notification_transactions
                ALTER COLUMN notification_type TYPE text
                USING CASE notification_type
                    WHEN 0 THEN 'Email'
                    WHEN 1 THEN 'HTTP'
                END;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE notification_providers
                ALTER COLUMN provider_type TYPE text
                USING CASE provider_type
                    WHEN 0 THEN 'Email'
                    WHEN 1 THEN 'HTTP'
                END;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE guard_notifications
                ALTER COLUMN notification_type TYPE text
                USING CASE notification_type
                    WHEN 0 THEN 'Email'
                    WHEN 1 THEN 'HTTP'
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE notification_transactions
                ALTER COLUMN notification_type TYPE integer
                USING CASE notification_type
                    WHEN 'Email' THEN 0
                    WHEN 'HTTP' THEN 1
                END;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE notification_providers
                ALTER COLUMN provider_type TYPE integer
                USING CASE provider_type
                    WHEN 'Email' THEN 0
                    WHEN 'HTTP' THEN 1
                END;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE guard_notifications
                ALTER COLUMN notification_type TYPE integer
                USING CASE notification_type
                    WHEN 'Email' THEN 0
                    WHEN 'HTTP' THEN 1
                END;
                """);
        }
    }
}
