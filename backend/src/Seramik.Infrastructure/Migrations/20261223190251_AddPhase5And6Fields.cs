using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Seramik.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase5And6Fields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "booking_number_seq");

            migrationBuilder.CreateSequence(
                name: "custom_order_number_seq");

            migrationBuilder.CreateSequence(
                name: "quote_number_seq");

            migrationBuilder.AddColumn<string>(
                name: "meta_description",
                table: "service_translations",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "slug",
                table: "service_translations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "admin_note",
                table: "custom_order_requests",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "budget_max",
                table: "custom_order_requests",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "budget_min",
                table: "custom_order_requests",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "currency",
                table: "custom_order_requests",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateOnly>(
                name: "desired_date",
                table: "custom_order_requests",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "request_number",
                table: "custom_order_requests",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "estimated_production_days",
                table: "custom_order_quotes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "reference_code",
                table: "bookings",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reminder_sent_at",
                table: "bookings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE service_translations
                SET slug = CASE
                    WHEN locale = 'tr' AND name = 'Çömlekçi Çarkı Deneyim Atölyesi' THEN 'comlekci-carki-deneyim-atolyesi'
                    WHEN locale = 'en' AND name = 'Pottery Wheel Workshop Experience' THEN 'pottery-wheel-workshop-experience'
                    ELSE 'hizmet-' || replace(id::text, '-', '')
                END
                WHERE slug = '' OR slug IS NULL;

                UPDATE custom_order_requests
                SET request_number = 'CST-' || replace(id::text, '-', ''),
                    currency = CASE WHEN currency = '' THEN 'TRY' ELSE currency END
                WHERE request_number = '' OR request_number IS NULL;

                UPDATE custom_order_quotes
                SET estimated_production_days = 14
                WHERE estimated_production_days <= 0;

                UPDATE bookings
                SET reference_code = 'RNV-' || replace(id::text, '-', '')
                WHERE reference_code = '' OR reference_code IS NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_service_translations_locale_slug",
                table: "service_translations",
                columns: new[] { "locale", "slug" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_custom_order_requests_request_number",
                table: "custom_order_requests",
                column: "request_number",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_custom_order_request_budget_max_non_negative",
                table: "custom_order_requests",
                sql: "budget_max IS NULL OR budget_max >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_custom_order_request_budget_min_non_negative",
                table: "custom_order_requests",
                sql: "budget_min IS NULL OR budget_min >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_custom_order_request_budget_range",
                table: "custom_order_requests",
                sql: "budget_min IS NULL OR budget_max IS NULL OR budget_max >= budget_min");

            migrationBuilder.AddCheckConstraint(
                name: "CK_custom_order_quote_days_positive",
                table: "custom_order_quotes",
                sql: "estimated_production_days > 0");

            migrationBuilder.CreateIndex(
                name: "ix_bookings_reference_code",
                table: "bookings",
                column: "reference_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_bookings_status_reminder_sent_at",
                table: "bookings",
                columns: new[] { "status", "reminder_sent_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_service_translations_locale_slug",
                table: "service_translations");

            migrationBuilder.DropIndex(
                name: "ix_custom_order_requests_request_number",
                table: "custom_order_requests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_custom_order_request_budget_max_non_negative",
                table: "custom_order_requests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_custom_order_request_budget_min_non_negative",
                table: "custom_order_requests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_custom_order_request_budget_range",
                table: "custom_order_requests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_custom_order_quote_days_positive",
                table: "custom_order_quotes");

            migrationBuilder.DropIndex(
                name: "ix_bookings_reference_code",
                table: "bookings");

            migrationBuilder.DropIndex(
                name: "ix_bookings_status_reminder_sent_at",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "meta_description",
                table: "service_translations");

            migrationBuilder.DropColumn(
                name: "slug",
                table: "service_translations");

            migrationBuilder.DropColumn(
                name: "admin_note",
                table: "custom_order_requests");

            migrationBuilder.DropColumn(
                name: "budget_max",
                table: "custom_order_requests");

            migrationBuilder.DropColumn(
                name: "budget_min",
                table: "custom_order_requests");

            migrationBuilder.DropColumn(
                name: "currency",
                table: "custom_order_requests");

            migrationBuilder.DropColumn(
                name: "desired_date",
                table: "custom_order_requests");

            migrationBuilder.DropColumn(
                name: "request_number",
                table: "custom_order_requests");

            migrationBuilder.DropColumn(
                name: "estimated_production_days",
                table: "custom_order_quotes");

            migrationBuilder.DropColumn(
                name: "reference_code",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "reminder_sent_at",
                table: "bookings");

            migrationBuilder.DropSequence(
                name: "booking_number_seq");

            migrationBuilder.DropSequence(
                name: "custom_order_number_seq");

            migrationBuilder.DropSequence(
                name: "quote_number_seq");
        }
    }
}
