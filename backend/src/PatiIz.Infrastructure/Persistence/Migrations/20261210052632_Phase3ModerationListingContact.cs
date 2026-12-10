using System;
using Microsoft.EntityFrameworkCore.Migrations;
using PatiIz.Domain.Cases;

#nullable disable

namespace PatiIz.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase3ModerationListingContact : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_search_cases_open_listing",
                table: "search_cases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_search_cases_status",
                table: "search_cases");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .Annotation("Npgsql:PostgresExtension:postgis", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:postgis", ",,");

            migrationBuilder.AddColumn<DateTime>(
                name: "active_since_utc",
                table: "search_cases",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "area_search_key",
                table: "search_cases",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            // Mevcut ilanlar: onay dönemi açılış zamanından başlar; arama anahtarı domain'deki
            // AreaSearch.Normalize ile aynı dönüşümle doldurulur.
            migrationBuilder.Sql(
                $"UPDATE search_cases SET active_since_utc = created_at_utc, " +
                $"area_search_key = lower(translate(btrim(area_name), '{AreaSearch.SqlTranslateFrom}', '{AreaSearch.SqlTranslateTo}'));");

            migrationBuilder.AddColumn<DateTime>(
                name: "contact_consent_at_utc",
                table: "search_cases",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "contact_email",
                table: "search_cases",
                type: "character varying(254)",
                maxLength: 254,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "contact_phone",
                table: "search_cases",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "listed_publicly",
                table: "search_cases",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "removal_reason",
                table: "search_cases",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "removed_by_sub",
                table: "search_cases",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "stale_reminder_sent_at_utc",
                table: "search_cases",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "case_reports",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    case_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    resolved_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    resolution = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    resolved_by_sub = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_case_reports", x => x.id);
                    table.CheckConstraint("ck_case_reports_reason", "reason IN ('Fake','Inappropriate','AlreadyFound','Duplicate','Other')");
                    table.CheckConstraint("ck_case_reports_resolution", "(resolved_at_utc IS NULL AND resolution IS NULL) OR (resolved_at_utc IS NOT NULL AND resolution IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_case_reports_cases_case_id",
                        column: x => x.case_id,
                        principalTable: "search_cases",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "case_view_counters",
                columns: table => new
                {
                    case_id = table.Column<Guid>(type: "uuid", nullable: false),
                    views = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_case_view_counters", x => x.case_id);
                    table.CheckConstraint("ck_case_view_counters_views", "views >= 0");
                    table.ForeignKey(
                        name: "fk_case_view_counters_cases_case_id",
                        column: x => x.case_id,
                        principalTable: "search_cases",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_search_cases_active_since_utc",
                table: "search_cases",
                column: "active_since_utc",
                filter: "status = 'Open'");

            migrationBuilder.CreateIndex(
                name: "ix_search_cases_area_search",
                table: "search_cases",
                column: "area_search_key",
                filter: "status = 'Open' AND listed_publicly")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_search_cases_open_listing",
                table: "search_cases",
                columns: new[] { "created_at_utc", "public_id" },
                descending: new bool[0],
                filter: "status = 'Open' AND listed_publicly");

            migrationBuilder.AddCheckConstraint(
                name: "ck_search_cases_contact_consent",
                table: "search_cases",
                sql: "(contact_phone IS NULL AND contact_email IS NULL) OR contact_consent_at_utc IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_search_cases_removal",
                table: "search_cases",
                sql: "status <> 'Removed' OR removal_reason IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_search_cases_status",
                table: "search_cases",
                sql: "status IN ('Open','Found','Closed','Archived','Removed')");

            migrationBuilder.CreateIndex(
                name: "ix_case_reports_case_id",
                table: "case_reports",
                column: "case_id");

            migrationBuilder.CreateIndex(
                name: "ix_case_reports_pending",
                table: "case_reports",
                column: "created_at_utc",
                filter: "resolved_at_utc IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "case_reports");

            migrationBuilder.DropTable(
                name: "case_view_counters");

            migrationBuilder.DropIndex(
                name: "ix_search_cases_active_since_utc",
                table: "search_cases");

            migrationBuilder.DropIndex(
                name: "ix_search_cases_area_search",
                table: "search_cases");

            migrationBuilder.DropIndex(
                name: "ix_search_cases_open_listing",
                table: "search_cases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_search_cases_contact_consent",
                table: "search_cases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_search_cases_removal",
                table: "search_cases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_search_cases_status",
                table: "search_cases");

            migrationBuilder.DropColumn(
                name: "active_since_utc",
                table: "search_cases");

            migrationBuilder.DropColumn(
                name: "area_search_key",
                table: "search_cases");

            migrationBuilder.DropColumn(
                name: "contact_consent_at_utc",
                table: "search_cases");

            migrationBuilder.DropColumn(
                name: "contact_email",
                table: "search_cases");

            migrationBuilder.DropColumn(
                name: "contact_phone",
                table: "search_cases");

            migrationBuilder.DropColumn(
                name: "listed_publicly",
                table: "search_cases");

            migrationBuilder.DropColumn(
                name: "removal_reason",
                table: "search_cases");

            migrationBuilder.DropColumn(
                name: "removed_by_sub",
                table: "search_cases");

            migrationBuilder.DropColumn(
                name: "stale_reminder_sent_at_utc",
                table: "search_cases");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:postgis", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:postgis", ",,");

            migrationBuilder.CreateIndex(
                name: "ix_search_cases_open_listing",
                table: "search_cases",
                columns: new[] { "created_at_utc", "public_id" },
                descending: new bool[0],
                filter: "status = 'Open'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_search_cases_status",
                table: "search_cases",
                sql: "status IN ('Open','Found','Closed')");
        }
    }
}
