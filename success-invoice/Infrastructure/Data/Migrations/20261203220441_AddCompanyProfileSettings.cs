using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SuccessInvoice.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyProfileSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CompanyAddress",
                table: "AspNetUsers",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanyEmail",
                table: "AspNetUsers",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanyLogoBlobPath",
                table: "AspNetUsers",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanyPhone",
                table: "AspNetUsers",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompanyTaxId",
                table: "AspNetUsers",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompanyAddress",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "CompanyEmail",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "CompanyLogoBlobPath",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "CompanyPhone",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "CompanyTaxId",
                table: "AspNetUsers");
        }
    }
}
