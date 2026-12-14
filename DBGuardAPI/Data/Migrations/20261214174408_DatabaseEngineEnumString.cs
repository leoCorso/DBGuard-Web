using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DBGuardAPI.Data.Migrations
{
    /// <inheritdoc />
    public partial class DatabaseEngineEnumString : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE guard_change_transactions
                ALTER COLUMN database_connection_engine TYPE text
                USING CASE database_connection_engine
                    WHEN 0 THEN 'PostgreSQL'
                    WHEN 1 THEN 'SQLite'
                    WHEN 2 THEN 'SQLServer'
                    WHEN 3 THEN 'MySql'
                END;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE database_connections
                ALTER COLUMN database_engine TYPE text
                USING CASE database_engine
                    WHEN 0 THEN 'PostgreSQL'
                    WHEN 1 THEN 'SQLite'
                    WHEN 2 THEN 'SQLServer'
                    WHEN 3 THEN 'MySql'
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE guard_change_transactions
                ALTER COLUMN database_connection_engine TYPE integer
                USING CASE database_connection_engine
                    WHEN 'PostgreSQL' THEN 0
                    WHEN 'SQLite' THEN 1
                    WHEN 'SQLServer' THEN 2
                    WHEN 'MySql' THEN 3
                END;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE database_connections
                ALTER COLUMN database_engine TYPE integer
                USING CASE database_engine
                    WHEN 'PostgreSQL' THEN 0
                    WHEN 'SQLite' THEN 1
                    WHEN 'SQLServer' THEN 2
                    WHEN 'MySql' THEN 3
                END;
                """);
        }
    }
}
