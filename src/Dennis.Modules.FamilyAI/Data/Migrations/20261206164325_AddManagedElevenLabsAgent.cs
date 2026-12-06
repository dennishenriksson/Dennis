using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dennis.Modules.FamilyAI.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddManagedElevenLabsAgent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ElevenLabsAgentManaged",
                schema: "familyai",
                table: "Personalities",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ElevenLabsAgentManaged",
                schema: "familyai",
                table: "Personalities");
        }
    }
}
