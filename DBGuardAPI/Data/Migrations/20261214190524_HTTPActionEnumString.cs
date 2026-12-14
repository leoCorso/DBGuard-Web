using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DBGuardAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class HTTPActionEnumString : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE notification_transactions
                ALTER COLUMN http_method TYPE text
                USING CASE http_method
                    WHEN 0 THEN 'Get'
                    WHEN 1 THEN 'Post'
                    WHEN 2 THEN 'Put'
                    WHEN 3 THEN 'Patch'
                    WHEN 4 THEN 'Delete'
                END;
                """);

            migrationBuilder.Sql("""
                ALTER TABLE guard_notifications
                ALTER COLUMN http_method TYPE text
                USING CASE http_method
                    WHEN 0 THEN 'Get'
                    WHEN 1 THEN 'Post'
                    WHEN 2 THEN 'Put'
                    WHEN 3 THEN 'Patch'
                    WHEN 4 THEN 'Delete'
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE notification_transactions
                ALTER COLUMN http_method TYPE integer
                USING CASE http_method
                    WHEN 'Get' THEN 0
                    WHEN 'Post' THEN 1
                    WHEN 'Put' THEN 2
                    WHEN 'Patch' THEN 3
                    WHEN 'Delete' THEN 4
                END;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE guard_notifications
                ALTER COLUMN http_method TYPE integer
                USING CASE http_method
                    WHEN 'Get' THEN 0
                    WHEN 'Post' THEN 1
                    WHEN 'Put' THEN 2
                    WHEN 'Patch' THEN 3
                    WHEN 'Delete' THEN 4
                END;
                """);
        }
    }
}
