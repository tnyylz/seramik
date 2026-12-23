using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Seramik.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase4OrderFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "order_number_seq");

            migrationBuilder.AddColumn<string>(
                name: "billing_address_line1",
                table: "orders",
                type: "character varying(300)",
                maxLength: 300,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "billing_address_line2",
                table: "orders",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "billing_city",
                table: "orders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "billing_country",
                table: "orders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "billing_district",
                table: "orders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "billing_first_name",
                table: "orders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "billing_last_name",
                table: "orders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "billing_phone",
                table: "orders",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "billing_postal_code",
                table: "orders",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "legal_consent_accepted_at",
                table: "orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "legal_document_version",
                table: "orders",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "billing_address_line1",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "billing_address_line2",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "billing_city",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "billing_country",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "billing_district",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "billing_first_name",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "billing_last_name",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "billing_phone",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "billing_postal_code",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "legal_consent_accepted_at",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "legal_document_version",
                table: "orders");

            migrationBuilder.DropSequence(
                name: "order_number_seq");
        }
    }
}
