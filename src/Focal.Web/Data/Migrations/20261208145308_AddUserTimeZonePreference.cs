using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Focal.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUserTimeZonePreference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TimeZoneId",
                table: "UserPreferences",
                type: "TEXT",
                maxLength: 80,
                nullable: false,
                defaultValue: "UTC");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TimeZoneId",
                table: "UserPreferences");
        }
    }
}
