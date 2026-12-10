using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PatiIz.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PublicCaseListingIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_search_cases_open_listing",
                table: "search_cases",
                columns: new[] { "created_at_utc", "public_id" },
                descending: new bool[0],
                filter: "status = 'Open'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_search_cases_open_listing",
                table: "search_cases");
        }
    }
}
