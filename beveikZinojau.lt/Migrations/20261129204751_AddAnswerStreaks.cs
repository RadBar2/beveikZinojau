using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace beveikZinojau.lt.Migrations
{
    /// <inheritdoc />
    public partial class AddAnswerStreaks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BestStreak",
                table: "UserStats",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BestStreak",
                table: "GameResults",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BestStreak",
                table: "UserStats");

            migrationBuilder.DropColumn(
                name: "BestStreak",
                table: "GameResults");
        }
    }
}
