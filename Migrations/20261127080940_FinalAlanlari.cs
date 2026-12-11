using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StajEvrakDogrulama.Migrations
{
    /// <inheritdoc />
    public partial class FinalAlanlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FirmaAdi",
                table: "Ek16Belgeler",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "GoogleFormGonderildi",
                table: "Ek16Belgeler",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "GoogleFormSonuc",
                table: "Ek16Belgeler",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "GoogleFormUrl",
                table: "Ek16Belgeler",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "MuhendisBolumu",
                table: "Ek16Belgeler",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "MuhendisSayisi",
                table: "Ek16Belgeler",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OcrMetni",
                table: "Ek16Belgeler",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "StajBaslangic",
                table: "Ek16Belgeler",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StajBitis",
                table: "Ek16Belgeler",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StajGunSayisi",
                table: "Ek16Belgeler",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StajHaftaGunleri",
                table: "Ek16Belgeler",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "TamamlanmaTarihi",
                table: "Ek16Belgeler",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FirmaAdi",
                table: "Ek16Belgeler");

            migrationBuilder.DropColumn(
                name: "GoogleFormGonderildi",
                table: "Ek16Belgeler");

            migrationBuilder.DropColumn(
                name: "GoogleFormSonuc",
                table: "Ek16Belgeler");

            migrationBuilder.DropColumn(
                name: "GoogleFormUrl",
                table: "Ek16Belgeler");

            migrationBuilder.DropColumn(
                name: "MuhendisBolumu",
                table: "Ek16Belgeler");

            migrationBuilder.DropColumn(
                name: "MuhendisSayisi",
                table: "Ek16Belgeler");

            migrationBuilder.DropColumn(
                name: "OcrMetni",
                table: "Ek16Belgeler");

            migrationBuilder.DropColumn(
                name: "StajBaslangic",
                table: "Ek16Belgeler");

            migrationBuilder.DropColumn(
                name: "StajBitis",
                table: "Ek16Belgeler");

            migrationBuilder.DropColumn(
                name: "StajGunSayisi",
                table: "Ek16Belgeler");

            migrationBuilder.DropColumn(
                name: "StajHaftaGunleri",
                table: "Ek16Belgeler");

            migrationBuilder.DropColumn(
                name: "TamamlanmaTarihi",
                table: "Ek16Belgeler");
        }
    }
}
