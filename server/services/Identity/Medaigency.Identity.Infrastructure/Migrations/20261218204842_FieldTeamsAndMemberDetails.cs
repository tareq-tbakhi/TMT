using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Medaigency.Identity.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class FieldTeamsAndMemberDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "AccessUntil",
                table: "UserProfiles",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Phone",
                table: "UserProfiles",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string[]>(
                name: "Skills",
                table: "UserProfiles",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<Guid>(
                name: "TeamId",
                table: "UserProfiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FieldTeams",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Area = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    LeaderId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ChangedBy = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ChangedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FieldTeams", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserProfiles_AccessUntil",
                table: "UserProfiles",
                column: "AccessUntil",
                filter: "\"AccessUntil\" IS NOT NULL AND NOT \"IsDisabled\"");

            migrationBuilder.CreateIndex(
                name: "IX_UserProfiles_TeamId",
                table: "UserProfiles",
                column: "TeamId");

            migrationBuilder.CreateIndex(
                name: "IX_FieldTeams_OrganizationId",
                table: "FieldTeams",
                column: "OrganizationId");

            migrationBuilder.AddForeignKey(
                name: "FK_UserProfiles_FieldTeams_TeamId",
                table: "UserProfiles",
                column: "TeamId",
                principalTable: "FieldTeams",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_UserProfiles_FieldTeams_TeamId",
                table: "UserProfiles");

            migrationBuilder.DropTable(
                name: "FieldTeams");

            migrationBuilder.DropIndex(
                name: "IX_UserProfiles_AccessUntil",
                table: "UserProfiles");

            migrationBuilder.DropIndex(
                name: "IX_UserProfiles_TeamId",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "AccessUntil",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "Phone",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "Skills",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "TeamId",
                table: "UserProfiles");
        }
    }
}
