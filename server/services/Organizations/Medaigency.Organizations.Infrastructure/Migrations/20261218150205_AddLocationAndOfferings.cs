using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Medaigency.Organizations.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddLocationAndOfferings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "Organizations",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "Organizations",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Offerings",
                table: "Organizations",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Offerings",
                table: "Organizations");
        }
    }
}
