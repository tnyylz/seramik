using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Seramik.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddProductImageDimensions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "height",
                table: "product_images",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "width",
                table: "product_images",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "height",
                table: "product_images");

            migrationBuilder.DropColumn(
                name: "width",
                table: "product_images");
        }
    }
}
