using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace StajEvrakDogrulama.Migrations
{
    /// <inheritdoc />
    public partial class Ilk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Ek16Belgeler",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OgrenciId = table.Column<int>(type: "integer", nullable: false),
                    DosyaAdi = table.Column<string>(type: "text", nullable: false),
                    DosyaYolu = table.Column<string>(type: "text", nullable: false),
                    DosyaTuru = table.Column<string>(type: "text", nullable: false),
                    YuklenmeTarihi = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Durum = table.Column<string>(type: "text", nullable: false),
                    FormatKontrolu = table.Column<bool>(type: "boolean", nullable: false),
                    OgrenciBilgileriKontrolu = table.Column<bool>(type: "boolean", nullable: false),
                    TcKimlikKontrolu = table.Column<bool>(type: "boolean", nullable: false),
                    IletisimBilgileriKontrolu = table.Column<bool>(type: "boolean", nullable: false),
                    TarihKontrolu = table.Column<bool>(type: "boolean", nullable: false),
                    StajGunKontrolu = table.Column<bool>(type: "boolean", nullable: false),
                    ImzaKontrolu = table.Column<bool>(type: "boolean", nullable: false),
                    KaseKontrolu = table.Column<bool>(type: "boolean", nullable: false),
                    BosAlanKontrolu = table.Column<bool>(type: "boolean", nullable: false),
                    KontrolRaporu = table.Column<string>(type: "text", nullable: false),
                    StajHaftaGunleri = table.Column<string>(type: "text", nullable: false),
                    StajBaslangic = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    StajBitis = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    StajGunSayisi = table.Column<int>(type: "integer", nullable: true),
                    FirmaAdi = table.Column<string>(type: "text", nullable: false),
                    MuhendisSayisi = table.Column<int>(type: "integer", nullable: true),
                    MuhendisBolumu = table.Column<string>(type: "text", nullable: false),
                    OcrMetni = table.Column<string>(type: "text", nullable: false),
                    GoogleFormUrl = table.Column<string>(type: "text", nullable: false),
                    GoogleFormGonderildi = table.Column<bool>(type: "boolean", nullable: false),
                    GoogleFormSonuc = table.Column<string>(type: "text", nullable: false),
                    GoogleFormGonderilenVeri = table.Column<string>(type: "text", nullable: false),
                    GoogleFormGonderimTarihi = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    TamamlanmaTarihi = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ek16Belgeler", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GirisLoglari",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    KullaniciAdi = table.Column<string>(type: "text", nullable: false),
                    Basarili = table.Column<bool>(type: "boolean", nullable: false),
                    Aciklama = table.Column<string>(type: "text", nullable: false),
                    IpAdresi = table.Column<string>(type: "text", nullable: false),
                    Tarih = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GirisLoglari", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Kullanicilar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AdSoyad = table.Column<string>(type: "text", nullable: false),
                    KullaniciAdi = table.Column<string>(type: "text", nullable: false),
                    Eposta = table.Column<string>(type: "text", nullable: false),
                    SifreHash = table.Column<string>(type: "text", nullable: false),
                    Rol = table.Column<string>(type: "text", nullable: false),
                    BasarisizGirisSayisi = table.Column<int>(type: "integer", nullable: false),
                    KilitBitis = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Discriminator = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    TcKimlikNo = table.Column<string>(type: "text", nullable: true),
                    DogumTarihi = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    IkametgahAdresi = table.Column<string>(type: "text", nullable: true),
                    OgrenciNo = table.Column<string>(type: "text", nullable: true),
                    Bolum = table.Column<string>(type: "text", nullable: true),
                    Uyruk = table.Column<string>(type: "text", nullable: true),
                    TeslimYili = table.Column<string>(type: "text", nullable: true),
                    OncekiStajGunSayisi = table.Column<int>(type: "integer", nullable: true),
                    TelefonNo = table.Column<string>(type: "text", nullable: true),
                    SaglikYardimiDurumu = table.Column<string>(type: "text", nullable: true),
                    YoneticiUnvani = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kullanicilar", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BelgeDosyaIcerikleri",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Ek16BelgeId = table.Column<int>(type: "integer", nullable: false),
                    Icerik = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BelgeDosyaIcerikleri", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BelgeDosyaIcerikleri_Ek16Belgeler_Ek16BelgeId",
                        column: x => x.Ek16BelgeId,
                        principalTable: "Ek16Belgeler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BelgeDosyaIcerikleri_Ek16BelgeId",
                table: "BelgeDosyaIcerikleri",
                column: "Ek16BelgeId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BelgeDosyaIcerikleri");

            migrationBuilder.DropTable(
                name: "GirisLoglari");

            migrationBuilder.DropTable(
                name: "Kullanicilar");

            migrationBuilder.DropTable(
                name: "Ek16Belgeler");
        }
    }
}
