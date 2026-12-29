using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinansAI.Veri.Gocler
{
    /// <inheritdoc />
    public partial class KurlarVeTanitim : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Abonelikler_Hesaplar_HesapId",
                table: "Abonelikler");

            migrationBuilder.DropForeignKey(
                name: "FK_Islemler_Hesaplar_HesapId",
                table: "Islemler");

            migrationBuilder.DropForeignKey(
                name: "FK_Islemler_Hesaplar_KarsiHesapId",
                table: "Islemler");

            migrationBuilder.DropForeignKey(
                name: "FK_Kategoriler_Kategoriler_UstKategoriId",
                table: "Kategoriler");

            migrationBuilder.AddColumn<int>(
                name: "IslemId",
                table: "Taksitler",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Tanitim",
                table: "Kullanicilar",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "Kurlar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ParaBirimi = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    Tarih = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    TlKarsiligi = table.Column<long>(type: "INTEGER", nullable: false),
                    OlusturulmaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    GuncellenmeUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kurlar", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Kurlar_ParaBirimi_Tarih",
                table: "Kurlar",
                columns: new[] { "ParaBirimi", "Tarih" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Abonelikler_Hesaplar_HesapId",
                table: "Abonelikler",
                column: "HesapId",
                principalTable: "Hesaplar",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Islemler_Hesaplar_HesapId",
                table: "Islemler",
                column: "HesapId",
                principalTable: "Hesaplar",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Islemler_Hesaplar_KarsiHesapId",
                table: "Islemler",
                column: "KarsiHesapId",
                principalTable: "Hesaplar",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Kategoriler_Kategoriler_UstKategoriId",
                table: "Kategoriler",
                column: "UstKategoriId",
                principalTable: "Kategoriler",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Abonelikler_Hesaplar_HesapId",
                table: "Abonelikler");

            migrationBuilder.DropForeignKey(
                name: "FK_Islemler_Hesaplar_HesapId",
                table: "Islemler");

            migrationBuilder.DropForeignKey(
                name: "FK_Islemler_Hesaplar_KarsiHesapId",
                table: "Islemler");

            migrationBuilder.DropForeignKey(
                name: "FK_Kategoriler_Kategoriler_UstKategoriId",
                table: "Kategoriler");

            migrationBuilder.DropTable(
                name: "Kurlar");

            migrationBuilder.DropColumn(
                name: "IslemId",
                table: "Taksitler");

            migrationBuilder.DropColumn(
                name: "Tanitim",
                table: "Kullanicilar");

            migrationBuilder.AddForeignKey(
                name: "FK_Abonelikler_Hesaplar_HesapId",
                table: "Abonelikler",
                column: "HesapId",
                principalTable: "Hesaplar",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Islemler_Hesaplar_HesapId",
                table: "Islemler",
                column: "HesapId",
                principalTable: "Hesaplar",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Islemler_Hesaplar_KarsiHesapId",
                table: "Islemler",
                column: "KarsiHesapId",
                principalTable: "Hesaplar",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Kategoriler_Kategoriler_UstKategoriId",
                table: "Kategoriler",
                column: "UstKategoriId",
                principalTable: "Kategoriler",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
