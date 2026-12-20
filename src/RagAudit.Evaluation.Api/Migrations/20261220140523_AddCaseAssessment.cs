using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RagAudit.Evaluation.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddCaseAssessment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AssessmentJson",
                table: "evaluation_cases",
                type: "jsonb",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AssessmentJson",
                table: "evaluation_cases");
        }
    }
}
