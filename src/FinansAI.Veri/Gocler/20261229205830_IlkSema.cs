using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FinansAI.Veri.Gocler
{
    /// <inheritdoc />
    public partial class IlkSema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DenetimKayitlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ZamanUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Olay = table.Column<int>(type: "INTEGER", nullable: false),
                    KullaniciAdi = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Ayrinti = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    OncekiOzet = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Ozet = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DenetimKayitlari", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Kullanicilar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    KullaniciAdi = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    AdSoyad = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    ParolaOzeti = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Rol = table.Column<int>(type: "INTEGER", nullable: false),
                    HataliGirisSayisi = table.Column<int>(type: "INTEGER", nullable: false),
                    KilitBitisUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    SonGirisUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IkiAdimSirri = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    SonIkiAdimZamani = table.Column<long>(type: "INTEGER", nullable: false),
                    OlusturulmaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    GuncellenmeUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kullanicilar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Borclar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    KisiVeyaKurum = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    Yon = table.Column<int>(type: "INTEGER", nullable: false),
                    Toplam = table.Column<long>(type: "INTEGER", nullable: false),
                    Aciklama = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    OlusturulmaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    GuncellenmeUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    KullaniciId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Borclar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Borclar_Kullanicilar_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Etiketler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Ad = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    OlusturulmaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    GuncellenmeUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    KullaniciId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Etiketler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Etiketler_Kullanicilar_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Hedefler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Ad = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    HedefTutar = table.Column<long>(type: "INTEGER", nullable: false),
                    SonTarih = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Renk = table.Column<string>(type: "TEXT", maxLength: 7, nullable: false),
                    OlusturulmaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    GuncellenmeUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    KullaniciId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Hedefler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Hedefler_Kullanicilar_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Hesaplar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Ad = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    ParaBirimi = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    AcilisBakiyesi = table.Column<long>(type: "INTEGER", nullable: false),
                    Renk = table.Column<string>(type: "TEXT", maxLength: 7, nullable: false),
                    Arsivlendi = table.Column<bool>(type: "INTEGER", nullable: false),
                    Tur = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Iban = table.Column<string>(type: "TEXT", maxLength: 26, nullable: true),
                    EkHesapLimiti = table.Column<long>(type: "INTEGER", nullable: true),
                    Limit = table.Column<long>(type: "INTEGER", nullable: true),
                    HesapKesimGunu = table.Column<int>(type: "INTEGER", nullable: true),
                    SonOdemeGunu = table.Column<int>(type: "INTEGER", nullable: true),
                    OlusturulmaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    GuncellenmeUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    KullaniciId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Hesaplar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Hesaplar_Kullanicilar_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Kategoriler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Ad = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Tur = table.Column<int>(type: "INTEGER", nullable: false),
                    Renk = table.Column<string>(type: "TEXT", maxLength: 7, nullable: false),
                    Simge = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    UstKategoriId = table.Column<int>(type: "INTEGER", nullable: true),
                    OlusturulmaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    GuncellenmeUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    KullaniciId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kategoriler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Kategoriler_Kategoriler_UstKategoriId",
                        column: x => x.UstKategoriId,
                        principalTable: "Kategoriler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Kategoriler_Kullanicilar_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "KurtarmaKodlari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Ozet = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    KullaniciId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KurtarmaKodlari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_KurtarmaKodlari_Kullanicilar_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Taksitler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Sira = table.Column<int>(type: "INTEGER", nullable: false),
                    Tutar = table.Column<long>(type: "INTEGER", nullable: false),
                    Vade = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    OdemeTarihi = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    BorcId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Taksitler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Taksitler_Borclar_BorcId",
                        column: x => x.BorcId,
                        principalTable: "Borclar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "HedefKatkilari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Tutar = table.Column<long>(type: "INTEGER", nullable: false),
                    Tarih = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    HedefId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HedefKatkilari", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HedefKatkilari_Hedefler_HedefId",
                        column: x => x.HedefId,
                        principalTable: "Hedefler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Abonelikler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Ad = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Tutar = table.Column<long>(type: "INTEGER", nullable: false),
                    Periyot = table.Column<int>(type: "INTEGER", nullable: false),
                    IlkOdeme = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    OdenenSayisi = table.Column<int>(type: "INTEGER", nullable: false),
                    HesapId = table.Column<int>(type: "INTEGER", nullable: false),
                    KategoriId = table.Column<int>(type: "INTEGER", nullable: true),
                    Aktif = table.Column<bool>(type: "INTEGER", nullable: false),
                    OlusturulmaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    GuncellenmeUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    KullaniciId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Abonelikler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Abonelikler_Hesaplar_HesapId",
                        column: x => x.HesapId,
                        principalTable: "Hesaplar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Abonelikler_Kategoriler_KategoriId",
                        column: x => x.KategoriId,
                        principalTable: "Kategoriler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Abonelikler_Kullanicilar_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Butceler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    KategoriId = table.Column<int>(type: "INTEGER", nullable: false),
                    Yil = table.Column<int>(type: "INTEGER", nullable: false),
                    Ay = table.Column<int>(type: "INTEGER", nullable: false),
                    Limit = table.Column<long>(type: "INTEGER", nullable: false),
                    UyariYuzdesi = table.Column<int>(type: "INTEGER", nullable: false),
                    OlusturulmaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    GuncellenmeUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    KullaniciId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Butceler", x => x.Id);
                    table.CheckConstraint("CK_Butceler_Limit", "\"Limit\" > 0");
                    table.ForeignKey(
                        name: "FK_Butceler_Kategoriler_KategoriId",
                        column: x => x.KategoriId,
                        principalTable: "Kategoriler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Butceler_Kullanicilar_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Islemler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    HesapId = table.Column<int>(type: "INTEGER", nullable: false),
                    Tutar = table.Column<long>(type: "INTEGER", nullable: false),
                    Tarih = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Aciklama = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Not = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    Kaynak = table.Column<int>(type: "INTEGER", nullable: false),
                    Tur = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    KategoriId = table.Column<int>(type: "INTEGER", nullable: true),
                    TahminGuveni = table.Column<double>(type: "REAL", nullable: true),
                    KarsiHesapId = table.Column<int>(type: "INTEGER", nullable: true),
                    KarsiTutar = table.Column<long>(type: "INTEGER", nullable: true),
                    OlusturulmaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    GuncellenmeUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    KullaniciId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Islemler", x => x.Id);
                    table.CheckConstraint("CK_Islemler_Tutar", "\"Tutar\" > 0");
                    table.ForeignKey(
                        name: "FK_Islemler_Hesaplar_HesapId",
                        column: x => x.HesapId,
                        principalTable: "Hesaplar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Islemler_Hesaplar_KarsiHesapId",
                        column: x => x.KarsiHesapId,
                        principalTable: "Hesaplar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Islemler_Kategoriler_KategoriId",
                        column: x => x.KategoriId,
                        principalTable: "Kategoriler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Islemler_Kullanicilar_KullaniciId",
                        column: x => x.KullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "IslemEtiketleri",
                columns: table => new
                {
                    EtiketlerId = table.Column<int>(type: "INTEGER", nullable: false),
                    IslemId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IslemEtiketleri", x => new { x.EtiketlerId, x.IslemId });
                    table.ForeignKey(
                        name: "FK_IslemEtiketleri_Etiketler_EtiketlerId",
                        column: x => x.EtiketlerId,
                        principalTable: "Etiketler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_IslemEtiketleri_Islemler_IslemId",
                        column: x => x.IslemId,
                        principalTable: "Islemler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Abonelikler_HesapId",
                table: "Abonelikler",
                column: "HesapId");

            migrationBuilder.CreateIndex(
                name: "IX_Abonelikler_KategoriId",
                table: "Abonelikler",
                column: "KategoriId");

            migrationBuilder.CreateIndex(
                name: "IX_Abonelikler_KullaniciId",
                table: "Abonelikler",
                column: "KullaniciId");

            migrationBuilder.CreateIndex(
                name: "IX_Borclar_KullaniciId",
                table: "Borclar",
                column: "KullaniciId");

            migrationBuilder.CreateIndex(
                name: "IX_Butceler_KategoriId",
                table: "Butceler",
                column: "KategoriId");

            migrationBuilder.CreateIndex(
                name: "IX_Butceler_KullaniciId_KategoriId_Yil_Ay",
                table: "Butceler",
                columns: new[] { "KullaniciId", "KategoriId", "Yil", "Ay" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DenetimKayitlari_KullaniciAdi_Id",
                table: "DenetimKayitlari",
                columns: new[] { "KullaniciAdi", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Etiketler_KullaniciId_Ad",
                table: "Etiketler",
                columns: new[] { "KullaniciId", "Ad" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HedefKatkilari_HedefId",
                table: "HedefKatkilari",
                column: "HedefId");

            migrationBuilder.CreateIndex(
                name: "IX_Hedefler_KullaniciId",
                table: "Hedefler",
                column: "KullaniciId");

            migrationBuilder.CreateIndex(
                name: "IX_Hesaplar_KullaniciId_Ad",
                table: "Hesaplar",
                columns: new[] { "KullaniciId", "Ad" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IslemEtiketleri_IslemId",
                table: "IslemEtiketleri",
                column: "IslemId");

            migrationBuilder.CreateIndex(
                name: "IX_Islemler_HesapId",
                table: "Islemler",
                column: "HesapId");

            migrationBuilder.CreateIndex(
                name: "IX_Islemler_KarsiHesapId",
                table: "Islemler",
                column: "KarsiHesapId");

            migrationBuilder.CreateIndex(
                name: "IX_Islemler_KategoriId",
                table: "Islemler",
                column: "KategoriId");

            migrationBuilder.CreateIndex(
                name: "IX_Islemler_KullaniciId_Tarih",
                table: "Islemler",
                columns: new[] { "KullaniciId", "Tarih" });

            migrationBuilder.CreateIndex(
                name: "IX_Kategoriler_KullaniciId_Tur_Ad",
                table: "Kategoriler",
                columns: new[] { "KullaniciId", "Tur", "Ad" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Kategoriler_UstKategoriId",
                table: "Kategoriler",
                column: "UstKategoriId");

            migrationBuilder.CreateIndex(
                name: "IX_Kullanicilar_KullaniciAdi",
                table: "Kullanicilar",
                column: "KullaniciAdi",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KurtarmaKodlari_KullaniciId",
                table: "KurtarmaKodlari",
                column: "KullaniciId");

            migrationBuilder.CreateIndex(
                name: "IX_Taksitler_BorcId_Sira",
                table: "Taksitler",
                columns: new[] { "BorcId", "Sira" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Abonelikler");

            migrationBuilder.DropTable(
                name: "Butceler");

            migrationBuilder.DropTable(
                name: "DenetimKayitlari");

            migrationBuilder.DropTable(
                name: "HedefKatkilari");

            migrationBuilder.DropTable(
                name: "IslemEtiketleri");

            migrationBuilder.DropTable(
                name: "KurtarmaKodlari");

            migrationBuilder.DropTable(
                name: "Taksitler");

            migrationBuilder.DropTable(
                name: "Hedefler");

            migrationBuilder.DropTable(
                name: "Etiketler");

            migrationBuilder.DropTable(
                name: "Islemler");

            migrationBuilder.DropTable(
                name: "Borclar");

            migrationBuilder.DropTable(
                name: "Hesaplar");

            migrationBuilder.DropTable(
                name: "Kategoriler");

            migrationBuilder.DropTable(
                name: "Kullanicilar");
        }
    }
}
