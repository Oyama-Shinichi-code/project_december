using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectDecember.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddMinutesFromNearestStation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MinutesFromNearestStation",
                table: "Profiles",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MinutesFromNearestStation",
                table: "Profiles");
        }
    }
}
