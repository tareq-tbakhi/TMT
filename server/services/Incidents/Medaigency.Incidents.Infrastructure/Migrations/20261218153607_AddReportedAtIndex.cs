using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Medaigency.Incidents.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddReportedAtIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Incidents_ReportedAt",
                table: "Incidents",
                column: "ReportedAt",
                descending: new bool[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Incidents_ReportedAt",
                table: "Incidents");
        }
    }
}
