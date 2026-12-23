using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Seramik.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEmailOutboxCalendarIcs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "calendar_ics",
                table: "email_outboxes",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "calendar_ics",
                table: "email_outboxes");
        }
    }
}
