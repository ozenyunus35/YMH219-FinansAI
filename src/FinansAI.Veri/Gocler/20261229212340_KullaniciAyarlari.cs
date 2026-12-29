using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinansAI.Veri.Gocler
{
    /// <inheritdoc />
    public partial class KullaniciAyarlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Ayarlar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Ad = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Deger = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    OlusturulmaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    GuncellenmeUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    KullaniciId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ayarlar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Ayarlar_Kullanicilar_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Ayarlar_KullaniciId_Ad",
                table: "Ayarlar",
                columns: new[] { "KullaniciId", "Ad" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Ayarlar");
        }
    }
}
