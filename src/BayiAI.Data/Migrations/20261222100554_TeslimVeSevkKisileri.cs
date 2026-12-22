using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BayiAI.Data.Migrations
{
    /// <inheritdoc />
    public partial class TeslimVeSevkKisileri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TeslimEden",
                table: "StokHareket",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Goturen",
                table: "Sevkiyat",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SevkEdenId",
                table: "Sevkiyat",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TeslimEdenId",
                table: "Sevkiyat",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sevkiyat_SevkEdenId",
                table: "Sevkiyat",
                column: "SevkEdenId");

            migrationBuilder.CreateIndex(
                name: "IX_Sevkiyat_TeslimEdenId",
                table: "Sevkiyat",
                column: "TeslimEdenId");

            migrationBuilder.AddForeignKey(
                name: "FK_Sevkiyat_Kullanici_SevkEdenId",
                table: "Sevkiyat",
                column: "SevkEdenId",
                principalTable: "Kullanici",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Sevkiyat_Kullanici_TeslimEdenId",
                table: "Sevkiyat",
                column: "TeslimEdenId",
                principalTable: "Kullanici",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Eski sevkiyatlar: Yola çıkaran kişi stok hareketlerinden, teslimi kaydeden kişi işlem kayıtlarından bulunur.
            migrationBuilder.Sql(@"
                UPDATE s SET SevkEdenId = h.KullaniciId
                FROM Sevkiyat s
                CROSS APPLY (SELECT TOP 1 KullaniciId FROM StokHareket WHERE SevkiyatId = s.Id ORDER BY Id) h;

                UPDATE s SET TeslimEdenId = l.KullaniciId
                FROM Sevkiyat s
                CROSS APPLY (SELECT TOP 1 l.KullaniciId FROM IslemLog l
                             JOIN Kullanici k ON k.Id = l.KullaniciId
                             WHERE l.TabloAdi = 'Sevkiyat' AND l.Islem = 'Teslim' AND l.KayitId = s.Id ORDER BY l.Id) l
                WHERE s.TeslimTarihi IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Sevkiyat_Kullanici_SevkEdenId",
                table: "Sevkiyat");

            migrationBuilder.DropForeignKey(
                name: "FK_Sevkiyat_Kullanici_TeslimEdenId",
                table: "Sevkiyat");

            migrationBuilder.DropIndex(
                name: "IX_Sevkiyat_SevkEdenId",
                table: "Sevkiyat");

            migrationBuilder.DropIndex(
                name: "IX_Sevkiyat_TeslimEdenId",
                table: "Sevkiyat");

            migrationBuilder.DropColumn(
                name: "TeslimEden",
                table: "StokHareket");

            migrationBuilder.DropColumn(
                name: "Goturen",
                table: "Sevkiyat");

            migrationBuilder.DropColumn(
                name: "SevkEdenId",
                table: "Sevkiyat");

            migrationBuilder.DropColumn(
                name: "TeslimEdenId",
                table: "Sevkiyat");
        }
    }
}
