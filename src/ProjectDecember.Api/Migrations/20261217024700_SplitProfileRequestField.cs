using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProjectDecember.Api.Migrations
{
    /// <inheritdoc />
    public partial class SplitProfileRequestField : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Request",
                table: "Profiles",
                newName: "RequestFreeText");

            migrationBuilder.AddColumn<string>(
                name: "DesiredCommuteTime",
                table: "Profiles",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DesiredEnvironment",
                table: "Profiles",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DesiredWorkContent",
                table: "Profiles",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DesiredWorkStyle",
                table: "Profiles",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DesiredCommuteTime",
                table: "Profiles");

            migrationBuilder.DropColumn(
                name: "DesiredEnvironment",
                table: "Profiles");

            migrationBuilder.DropColumn(
                name: "DesiredWorkContent",
                table: "Profiles");

            migrationBuilder.DropColumn(
                name: "DesiredWorkStyle",
                table: "Profiles");

            migrationBuilder.RenameColumn(
                name: "RequestFreeText",
                table: "Profiles",
                newName: "Request");
        }
    }
}
