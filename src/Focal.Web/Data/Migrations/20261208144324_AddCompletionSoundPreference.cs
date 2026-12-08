using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Focal.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCompletionSoundPreference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CompletionSound",
                table: "UserPreferences",
                type: "TEXT",
                maxLength: 40,
                nullable: false,
                defaultValue: "WarmPiano");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompletionSound",
                table: "UserPreferences");
        }
    }
}
