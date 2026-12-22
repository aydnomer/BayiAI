using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BayiAI.Data.Migrations
{
    /// <inheritdoc />
    public partial class IptalVeEsZamanlilik : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Fatura_SiparisId",
                table: "Fatura");

            migrationBuilder.AddColumn<byte[]>(
                name: "Versiyon",
                table: "Urun",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "Versiyon",
                table: "Siparis",
                type: "rowversion",
                rowVersion: true,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Fatura_SiparisId",
                table: "Fatura",
                column: "SiparisId",
                unique: true,
                filter: "[SilindiMi] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Fatura_SiparisId",
                table: "Fatura");

            migrationBuilder.DropColumn(
                name: "Versiyon",
                table: "Urun");

            migrationBuilder.DropColumn(
                name: "Versiyon",
                table: "Siparis");

            migrationBuilder.CreateIndex(
                name: "IX_Fatura_SiparisId",
                table: "Fatura",
                column: "SiparisId",
                unique: true);
        }
    }
}
