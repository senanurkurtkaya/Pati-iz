using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PatiIz.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Faz 2: ASP.NET Core Identity kaldırılır, kimlik Keycloak'a geçer.
    /// Veri korunur: vaka sahipliği owner_id (uuid) → owner_sub (metin) olarak taşınır ve Identity kullanıcılarının
    /// e-postaları owner_profiles'a kopyalanır. Keycloak'a kullanıcılar aynı kimlik (id) ile aktarılırsa
    /// (bkz. README, "Identity'den Keycloak'a geçiş") eski vakalar sahipleriyle eşleşmeye devam eder.
    /// Geri alınamaz: Identity tabloları ve şifre özetleri silinir.
    /// </summary>
    public partial class Phase2KeycloakIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1) Sahiplik: önce yeni sütun doldurulur, sonra eski sütun ve FK kaldırılır.
            migrationBuilder.AddColumn<string>(
                name: "owner_sub",
                table: "search_cases",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);
            migrationBuilder.Sql("UPDATE search_cases SET owner_sub = owner_id::text;");
            migrationBuilder.AlterColumn<string>(
                name: "owner_sub",
                table: "search_cases",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255,
                oldNullable: true);

            // 2) Bildirim e-postası için asgari profil; mevcut doğrulanmış hesaplardan kopyalanır.
            migrationBuilder.CreateTable(
                name: "owner_profiles",
                columns: table => new
                {
                    subject = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    email_verified = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_sign_in_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_profiles", x => x.subject);
                });
            migrationBuilder.Sql("""
                INSERT INTO owner_profiles (subject, email, email_verified, created_at_utc, last_sign_in_at_utc)
                SELECT id::text, email, email_confirmed, created_at_utc, created_at_utc
                FROM users
                WHERE email IS NOT NULL
                ON CONFLICT (subject) DO NOTHING;
                """);

            // 3) Identity tabloları.
            migrationBuilder.DropForeignKey(
                name: "fk_search_cases_users_owner_id",
                table: "search_cases");
            migrationBuilder.DropIndex(
                name: "ix_search_cases_owner_id_created_at_utc",
                table: "search_cases");
            migrationBuilder.DropColumn(
                name: "owner_id",
                table: "search_cases");
            migrationBuilder.DropTable(name: "AspNetRoleClaims");
            migrationBuilder.DropTable(name: "AspNetUserClaims");
            migrationBuilder.DropTable(name: "AspNetUserLogins");
            migrationBuilder.DropTable(name: "AspNetUserRoles");
            migrationBuilder.DropTable(name: "AspNetUserTokens");
            migrationBuilder.DropTable(name: "AspNetRoles");
            migrationBuilder.DropTable(name: "users");

            migrationBuilder.CreateIndex(
                name: "ix_search_cases_owner_sub_created_at_utc",
                table: "search_cases",
                columns: new[] { "owner_sub", "created_at_utc" });

            // 4) BFF oturumları: çerez yalnız id taşır; bilet şifreli.
            migrationBuilder.CreateTable(
                name: "auth_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ticket = table.Column<byte[]>(type: "bytea", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_renewed_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_auth_sessions", x => x.id);
                });
            migrationBuilder.CreateIndex(
                name: "ix_auth_sessions_expires_at_utc",
                table: "auth_sessions",
                column: "expires_at_utc");
            migrationBuilder.CreateIndex(
                name: "ix_auth_sessions_subject",
                table: "auth_sessions",
                column: "subject");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException(
                "Keycloak geçişi geri alınamaz: Identity tabloları ve şifre özetleri silindi. Yedekten dönün.");
    }
}
