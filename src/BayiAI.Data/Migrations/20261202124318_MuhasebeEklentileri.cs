using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BayiAI.Data.Migrations
{
    /// <inheritdoc />
    public partial class MuhasebeEklentileri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Eposta",
                table: "Kullanici",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Telefon",
                table: "Kullanici",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BayiOzelFiyat",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BayiId = table.Column<int>(type: "int", nullable: false),
                    UrunId = table.Column<int>(type: "int", nullable: false),
                    Fiyat = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    KayitTarihi = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSDATETIME()"),
                    SilindiMi = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BayiOzelFiyat", x => x.Id);
                    table.CheckConstraint("CK_BayiOzelFiyat_Fiyat", "[Fiyat] > 0");
                    table.ForeignKey(
                        name: "FK_BayiOzelFiyat_Bayi_BayiId",
                        column: x => x.BayiId,
                        principalTable: "Bayi",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BayiOzelFiyat_Urun_UrunId",
                        column: x => x.UrunId,
                        principalTable: "Urun",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Masraf",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Tarih = table.Column<DateTime>(type: "datetime2", nullable: false),
                    KasaBankaId = table.Column<int>(type: "int", nullable: false),
                    Kategori = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Aciklama = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    KullaniciId = table.Column<int>(type: "int", nullable: false),
                    Tutar = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    KayitTarihi = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSDATETIME()"),
                    SilindiMi = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Masraf", x => x.Id);
                    table.CheckConstraint("CK_Masraf_Tutar", "[Tutar] > 0");
                    table.ForeignKey(
                        name: "FK_Masraf_KasaBanka_KasaBankaId",
                        column: x => x.KasaBankaId,
                        principalTable: "KasaBanka",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Masraf_Kullanici_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanici",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BayiOzelFiyat_BayiId_UrunId",
                table: "BayiOzelFiyat",
                columns: new[] { "BayiId", "UrunId" },
                unique: true,
                filter: "[SilindiMi] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_BayiOzelFiyat_UrunId",
                table: "BayiOzelFiyat",
                column: "UrunId");

            migrationBuilder.CreateIndex(
                name: "IX_Masraf_KasaBankaId",
                table: "Masraf",
                column: "KasaBankaId");

            migrationBuilder.CreateIndex(
                name: "IX_Masraf_KullaniciId",
                table: "Masraf",
                column: "KullaniciId");

            migrationBuilder.CreateIndex(
                name: "IX_Masraf_Tarih",
                table: "Masraf",
                column: "Tarih");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BayiOzelFiyat");

            migrationBuilder.DropTable(
                name: "Masraf");

            migrationBuilder.DropColumn(
                name: "Eposta",
                table: "Kullanici");

            migrationBuilder.DropColumn(
                name: "Telefon",
                table: "Kullanici");
        }
    }
}
