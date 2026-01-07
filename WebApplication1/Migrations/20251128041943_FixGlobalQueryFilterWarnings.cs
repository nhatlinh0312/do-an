using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebApplication1.Migrations
{
    /// <inheritdoc />
    public partial class FixGlobalQueryFilterWarnings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserTwoFactors_UserId",
                table: "UserTwoFactors");

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "UserTwoFactors",
                type: "nvarchar(450)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.CreateIndex(
                name: "IX_UserTwoFactors_UserId",
                table: "UserTwoFactors",
                column: "UserId",
                unique: true,
                filter: "[UserId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserTwoFactors_UserId",
                table: "UserTwoFactors");

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "UserTwoFactors",
                type: "nvarchar(450)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserTwoFactors_UserId",
                table: "UserTwoFactors",
                column: "UserId",
                unique: true);
        }
    }
}
