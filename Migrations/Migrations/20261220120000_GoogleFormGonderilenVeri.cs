using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using StajEvrakDogrulama.Data;

#nullable disable

namespace StajEvrakDogrulama.Migrations
{
    [DbContext(typeof(VeritabaniBaglami))]
    [Migration("20261220120000_GoogleFormGonderilenVeri")]
    public partial class GoogleFormGonderilenVeri : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GoogleFormGonderilenVeri",
                table: "Ek16Belgeler",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "GoogleFormGonderimTarihi",
                table: "Ek16Belgeler",
                type: "TEXT",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GoogleFormGonderilenVeri",
                table: "Ek16Belgeler");

            migrationBuilder.DropColumn(
                name: "GoogleFormGonderimTarihi",
                table: "Ek16Belgeler");
        }
    }
}