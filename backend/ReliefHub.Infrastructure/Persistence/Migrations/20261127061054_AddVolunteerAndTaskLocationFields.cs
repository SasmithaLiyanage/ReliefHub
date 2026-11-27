using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReliefHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddVolunteerAndTaskLocationFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AddressText",
                table: "VolunteerTasks",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "District",
                table: "VolunteerTasks",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Province",
                table: "VolunteerTasks",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AddressText",
                table: "Volunteers",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "District",
                table: "Volunteers",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Province",
                table: "Volunteers",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AddressText",
                table: "VolunteerTasks");

            migrationBuilder.DropColumn(
                name: "District",
                table: "VolunteerTasks");

            migrationBuilder.DropColumn(
                name: "Province",
                table: "VolunteerTasks");

            migrationBuilder.DropColumn(
                name: "AddressText",
                table: "Volunteers");

            migrationBuilder.DropColumn(
                name: "District",
                table: "Volunteers");

            migrationBuilder.DropColumn(
                name: "Province",
                table: "Volunteers");
        }
    }
}
