using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Focal.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase3StudyFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AmbientSpace",
                table: "UserPreferences",
                type: "TEXT",
                maxLength: 32,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<bool>(
                name: "EnableAmbientSound",
                table: "UserPreferences",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "EnableAmbientVisuals",
                table: "UserPreferences",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "EnablePostSessionRitual",
                table: "UserPreferences",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "EnablePreSessionRitual",
                table: "UserPreferences",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PostSessionRitualItems",
                table: "UserPreferences",
                type: "TEXT",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PreSessionRitualItems",
                table: "UserPreferences",
                type: "TEXT",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(
                """
                UPDATE "UserPreferences"
                SET "PreSessionRitualItems" = 'Clear workspace' || CHAR(10) || 'Put phone out of reach' || CHAR(10) || 'Review study objective'
                WHERE "PreSessionRitualItems" = '';

                UPDATE "UserPreferences"
                SET "PostSessionRitualItems" = 'Stretch and rest eyes' || CHAR(10) || 'Record key learning takeaways'
                WHERE "PostSessionRitualItems" = '';
                """);

            migrationBuilder.AddColumn<string>(
                name: "DifficultConcepts",
                table: "SessionReflections",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "KeyTakeaways",
                table: "SessionReflections",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TopicsToRevisit",
                table: "SessionReflections",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StudyPlanItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserId = table.Column<string>(type: "TEXT", maxLength: 450, nullable: false),
                    SubjectId = table.Column<int>(type: "INTEGER", nullable: true),
                    StudyTaskId = table.Column<int>(type: "INTEGER", nullable: true),
                    PlannedDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", maxLength: 140, nullable: false),
                    IntentionNote = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    ScheduledTimeLabel = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    PlannedMinutes = table.Column<int>(type: "INTEGER", nullable: true),
                    IsCompleted = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudyPlanItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudyPlanItems_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StudyPlanItems_StudyTasks_StudyTaskId",
                        column: x => x.StudyTaskId,
                        principalTable: "StudyTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_StudyPlanItems_Subjects_SubjectId",
                        column: x => x.SubjectId,
                        principalTable: "Subjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudyPlanItems_StudyTaskId",
                table: "StudyPlanItems",
                column: "StudyTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_StudyPlanItems_SubjectId",
                table: "StudyPlanItems",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_StudyPlanItems_UserId_PlannedDate_IsCompleted",
                table: "StudyPlanItems",
                columns: new[] { "UserId", "PlannedDate", "IsCompleted" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StudyPlanItems");

            migrationBuilder.DropColumn(
                name: "AmbientSpace",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "EnableAmbientSound",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "EnableAmbientVisuals",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "EnablePostSessionRitual",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "EnablePreSessionRitual",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "PostSessionRitualItems",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "PreSessionRitualItems",
                table: "UserPreferences");

            migrationBuilder.DropColumn(
                name: "DifficultConcepts",
                table: "SessionReflections");

            migrationBuilder.DropColumn(
                name: "KeyTakeaways",
                table: "SessionReflections");

            migrationBuilder.DropColumn(
                name: "TopicsToRevisit",
                table: "SessionReflections");
        }
    }
}
