using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

namespace PatiIz.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase1OutboxNotificationsPrivacy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Point>(
                name: "location",
                table: "sightings",
                type: "geography (point, 4326)",
                nullable: true,
                oldClrType: typeof(Point),
                oldType: "geography (point, 4326)");

            migrationBuilder.AddColumn<DateTime>(
                name: "contact_consent_at_utc",
                table: "sightings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "location_erased_at_utc",
                table: "sightings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "reporter_contact",
                table: "sightings",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "notify_on_new_sightings",
                table: "search_cases",
                type: "boolean",
                nullable: false,
                defaultValue: true); // mevcut vakalar için bildirim açık başlar

            migrationBuilder.CreateTable(
                name: "case_notification_states",
                columns: table => new
                {
                    case_id = table.Column<Guid>(type: "uuid", nullable: false),
                    last_sent_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    notified_through_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    digest_due_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_case_notification_states", x => x.case_id);
                    table.ForeignKey(
                        name: "fk_case_notification_states_cases_case_id",
                        column: x => x.case_id,
                        principalTable: "search_cases",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    available_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    processed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    failed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    last_error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outbox_messages", x => x.id);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_sightings_contact_consent",
                table: "sightings",
                sql: "reporter_contact IS NULL OR contact_consent_at_utc IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_sightings_location_erased",
                table: "sightings",
                sql: "location IS NOT NULL OR location_erased_at_utc IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_messages_pending",
                table: "outbox_messages",
                column: "available_at_utc",
                filter: "processed_at_utc IS NULL AND failed_at_utc IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_messages_processed_at_utc",
                table: "outbox_messages",
                column: "processed_at_utc",
                filter: "processed_at_utc IS NOT NULL");

            // Kayıt artık e-posta doğrulaması istiyor. Bu migration'dan önce açılmış hesaplar doğrulanmış sayılır;
            // aksi hâlde mevcut kullanıcılar giriş yapamazdı.
            migrationBuilder.Sql("UPDATE users SET email_confirmed = TRUE WHERE email_confirmed = FALSE;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "case_notification_states");

            migrationBuilder.DropTable(
                name: "outbox_messages");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sightings_contact_consent",
                table: "sightings");

            migrationBuilder.DropCheckConstraint(
                name: "ck_sightings_location_erased",
                table: "sightings");

            migrationBuilder.DropColumn(
                name: "contact_consent_at_utc",
                table: "sightings");

            migrationBuilder.DropColumn(
                name: "location_erased_at_utc",
                table: "sightings");

            migrationBuilder.DropColumn(
                name: "reporter_contact",
                table: "sightings");

            migrationBuilder.DropColumn(
                name: "notify_on_new_sightings",
                table: "search_cases");

            migrationBuilder.AlterColumn<Point>(
                name: "location",
                table: "sightings",
                type: "geography (point, 4326)",
                nullable: false,
                oldClrType: typeof(Point),
                oldType: "geography (point, 4326)",
                oldNullable: true);
        }
    }
}
