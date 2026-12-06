using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SuccessInvoice.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDynamicMultiCurrencySupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ExchangeRateTimestampUtc",
                table: "Invoices",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRateApplied",
                table: "InvoiceItems",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceCurrency",
                table: "InvoiceItems",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SourceUnitPrice",
                table: "InvoiceItems",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultCurrency",
                table: "AspNetUsers",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "USD");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExchangeRateTimestampUtc",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "ExchangeRateApplied",
                table: "InvoiceItems");

            migrationBuilder.DropColumn(
                name: "SourceCurrency",
                table: "InvoiceItems");

            migrationBuilder.DropColumn(
                name: "SourceUnitPrice",
                table: "InvoiceItems");

            migrationBuilder.DropColumn(
                name: "DefaultCurrency",
                table: "AspNetUsers");
        }
    }
}
