using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectDecember.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddDepartmentToProfileEducation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Department",
                table: "ProfileEducations",
                type: "TEXT",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Department",
                table: "ProfileEducations");
        }
    }
}
