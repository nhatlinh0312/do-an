using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebApplication1.Migrations
{
    /// <inheritdoc />
    public partial class UpdateNewsTableAddMissingColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Thêm cột Summary (đổi tên từ Excerpt nếu có)
            migrationBuilder.AddColumn<string>(
                name: "Summary",
                table: "News",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            // Thêm cột CloudinaryPublicId
            migrationBuilder.AddColumn<string>(
                name: "CloudinaryPublicId",
                table: "News",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            // Thêm cột Tags
            migrationBuilder.AddColumn<string>(
                name: "Tags",
                table: "News",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            // Thêm cột AuthorId
            migrationBuilder.AddColumn<string>(
                name: "AuthorId",
                table: "News",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            // Thêm cột MetaDescription
            migrationBuilder.AddColumn<string>(
                name: "MetaDescription",
                table: "News",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            // Thêm cột MetaKeywords
            migrationBuilder.AddColumn<string>(
                name: "MetaKeywords",
                table: "News",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            // Cập nhật Category từ NOT NULL thành NULL và tăng maxLength
            migrationBuilder.AlterColumn<string>(
                name: "Category",
                table: "News",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50,
                oldNullable: false);

            // Xóa cột Excerpt nếu tồn tại (đã thay bằng Summary)
            // Lưu ý: Nếu cột Excerpt không tồn tại, bỏ qua lỗi
            try
            {
                migrationBuilder.DropColumn(
                    name: "Excerpt",
                    table: "News");
            }
            catch
            {
                // Cột Excerpt không tồn tại, bỏ qua
            }

            // Tạo foreign key cho AuthorId
            migrationBuilder.CreateIndex(
                name: "IX_News_AuthorId",
                table: "News",
                column: "AuthorId");

            migrationBuilder.AddForeignKey(
                name: "FK_News_AspNetUsers_AuthorId",
                table: "News",
                column: "AuthorId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Xóa foreign key
            migrationBuilder.DropForeignKey(
                name: "FK_News_AspNetUsers_AuthorId",
                table: "News");

            migrationBuilder.DropIndex(
                name: "IX_News_AuthorId",
                table: "News");

            // Xóa các cột đã thêm
            migrationBuilder.DropColumn(
                name: "Summary",
                table: "News");

            migrationBuilder.DropColumn(
                name: "CloudinaryPublicId",
                table: "News");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "News");

            migrationBuilder.DropColumn(
                name: "AuthorId",
                table: "News");

            migrationBuilder.DropColumn(
                name: "MetaDescription",
                table: "News");

            migrationBuilder.DropColumn(
                name: "MetaKeywords",
                table: "News");

            // Khôi phục Category về trạng thái cũ
            migrationBuilder.AlterColumn<string>(
                name: "Category",
                table: "News",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);
        }
    }
}
