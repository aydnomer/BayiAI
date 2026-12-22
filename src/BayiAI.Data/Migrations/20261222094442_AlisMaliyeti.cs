using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BayiAI.Data.Migrations
{
    /// <inheritdoc />
    public partial class AlisMaliyeti : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AlisFiyati",
                table: "Urun",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BirimMaliyet",
                table: "StokHareket",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BirimMaliyet",
                table: "SiparisKalemi",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Urun_AlisFiyati",
                table: "Urun",
                sql: "[AlisFiyati] >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Urun_AlisFiyati",
                table: "Urun");

            migrationBuilder.DropColumn(
                name: "AlisFiyati",
                table: "Urun");

            migrationBuilder.DropColumn(
                name: "BirimMaliyet",
                table: "StokHareket");

            migrationBuilder.DropColumn(
                name: "BirimMaliyet",
                table: "SiparisKalemi");
        }
    }
}
