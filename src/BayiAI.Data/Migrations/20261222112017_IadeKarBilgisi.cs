using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BayiAI.Data.Migrations
{
    /// <inheritdoc />
    public partial class IadeKarBilgisi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Urun_UrunKodu",
                table: "Urun");

            migrationBuilder.DropIndex(
                name: "IX_KasaBanka_Ad",
                table: "KasaBanka");

            migrationBuilder.DropIndex(
                name: "IX_Bolge_Ad",
                table: "Bolge");

            migrationBuilder.DropIndex(
                name: "IX_Bayi_BayiKodu",
                table: "Bayi");

            migrationBuilder.DropIndex(
                name: "IX_Bayi_VergiNo",
                table: "Bayi");

            migrationBuilder.AddColumn<decimal>(
                name: "IadeBirimMaliyet",
                table: "CariHareket",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "IadeKdvHaric",
                table: "CariHareket",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IadeMiktar",
                table: "CariHareket",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IadeUrunId",
                table: "CariHareket",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Urun_UrunKodu",
                table: "Urun",
                column: "UrunKodu",
                unique: true,
                filter: "[SilindiMi] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_KasaBanka_Ad",
                table: "KasaBanka",
                column: "Ad",
                unique: true,
                filter: "[SilindiMi] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_CariHareket_IadeUrunId",
                table: "CariHareket",
                column: "IadeUrunId");

            migrationBuilder.CreateIndex(
                name: "IX_Bolge_Ad",
                table: "Bolge",
                column: "Ad",
                unique: true,
                filter: "[SilindiMi] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Bayi_BayiKodu",
                table: "Bayi",
                column: "BayiKodu",
                unique: true,
                filter: "[SilindiMi] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Bayi_VergiNo",
                table: "Bayi",
                column: "VergiNo",
                unique: true,
                filter: "[SilindiMi] = 0");

            migrationBuilder.AddForeignKey(
                name: "FK_CariHareket_Urun_IadeUrunId",
                table: "CariHareket",
                column: "IadeUrunId",
                principalTable: "Urun",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CariHareket_Urun_IadeUrunId",
                table: "CariHareket");

            migrationBuilder.DropIndex(
                name: "IX_Urun_UrunKodu",
                table: "Urun");

            migrationBuilder.DropIndex(
                name: "IX_KasaBanka_Ad",
                table: "KasaBanka");

            migrationBuilder.DropIndex(
                name: "IX_CariHareket_IadeUrunId",
                table: "CariHareket");

            migrationBuilder.DropIndex(
                name: "IX_Bolge_Ad",
                table: "Bolge");

            migrationBuilder.DropIndex(
                name: "IX_Bayi_BayiKodu",
                table: "Bayi");

            migrationBuilder.DropIndex(
                name: "IX_Bayi_VergiNo",
                table: "Bayi");

            migrationBuilder.DropColumn(
                name: "IadeBirimMaliyet",
                table: "CariHareket");

            migrationBuilder.DropColumn(
                name: "IadeKdvHaric",
                table: "CariHareket");

            migrationBuilder.DropColumn(
                name: "IadeMiktar",
                table: "CariHareket");

            migrationBuilder.DropColumn(
                name: "IadeUrunId",
                table: "CariHareket");

            migrationBuilder.CreateIndex(
                name: "IX_Urun_UrunKodu",
                table: "Urun",
                column: "UrunKodu",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KasaBanka_Ad",
                table: "KasaBanka",
                column: "Ad",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bolge_Ad",
                table: "Bolge",
                column: "Ad",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bayi_BayiKodu",
                table: "Bayi",
                column: "BayiKodu",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bayi_VergiNo",
                table: "Bayi",
                column: "VergiNo",
                unique: true);
        }
    }
}
