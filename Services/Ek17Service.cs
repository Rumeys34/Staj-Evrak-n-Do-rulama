using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using StajEvrakDogrulama.Models;

namespace StajEvrakDogrulama.Services
{
    // Templates/Ek17.xlsx (MF-OGR-EK-17 "Staj Başvuru Listesi") şablonunu doldurur.
    // Şablonda 17 öğrenci satırı vardır; daha fazla öğrenci varsa yeni sayfa açılır.
    public sealed class Ek17Service
    {
        private const int SayfaBasinaSatir = 17;
        private const int IlkSatir = 6;
        private const string SablonSayfaAdi = "Ek17 Formu";

        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        private readonly IWebHostEnvironment _env;

        public Ek17Service(IWebHostEnvironment env)
        {
            _env = env;
        }

        // Tek öğrenci
        public byte[] Uret(Ogrenci ogrenci, Ek16Belge belge, string duzenleyenAdSoyad = "")
            => TopluUret(new[] { (ogrenci, belge) }, duzenleyenAdSoyad);

        // Birden çok öğrenci (17'şerli sayfalar)
        public byte[] TopluUret(
            IReadOnlyList<(Ogrenci Ogrenci, Ek16Belge Belge)> kayitlar,
            string duzenleyenAdSoyad = "")
        {
            var sablonYolu = Path.Combine(_env.ContentRootPath, "Templates", "Ek17.xlsx");

            if (!File.Exists(sablonYolu))
                throw new FileNotFoundException(
                    "Ek-17 şablonu bulunamadı. Templates/Ek17.xlsx dosyasını projeye ekleyin.",
                    sablonYolu);

            using var kitap = new XLWorkbook(sablonYolu);
            var ilkSayfa = kitap.Worksheet(SablonSayfaAdi);

            var sayfaSayisi = Math.Max(1, (int)Math.Ceiling(kayitlar.Count / (double)SayfaBasinaSatir));
            var sayfalar = new List<IXLWorksheet> { ilkSayfa };

            // Önce boş şablonu çoğalt, sonra doldur.
            for (var i = 1; i < sayfaSayisi; i++)
                sayfalar.Add(ilkSayfa.CopyTo($"{SablonSayfaAdi} {i + 1}"));

            for (var s = 0; s < sayfaSayisi; s++)
            {
                var parca = kayitlar.Skip(s * SayfaBasinaSatir).Take(SayfaBasinaSatir).ToList();
                SayfayiDoldur(sayfalar[s], parca, s * SayfaBasinaSatir, duzenleyenAdSoyad);
            }

            using var bellek = new MemoryStream();
            kitap.SaveAs(bellek);
            return bellek.ToArray();
        }

        private static void SayfayiDoldur(
            IXLWorksheet ws,
            List<(Ogrenci Ogrenci, Ek16Belge Belge)> kayitlar,
            int oncekiSayisi,
            string duzenleyen)
        {
            if (kayitlar.Count > 0)
            {
                var bolum = BolumAdi(kayitlar[0].Ogrenci.Bolum);
                ws.Cell("B2").Value = $"KOCAELİ ÜNİVERSİTESİ {bolum} BÖLÜMÜ";
                ws.Cell("B3").Value =
                    $"{OgretimYili(kayitlar[0].Ogrenci, kayitlar[0].Belge)}   EĞİTİM ÖĞRETİM DÖNEMİ STAJ BAŞVURU LİSTESİ";
            }

            for (var i = 0; i < kayitlar.Count; i++)
            {
                var (o, b) = kayitlar[i];
                var satir = IlkSatir + i;

                var (ad, soyad) = AdSoyadAyir(o.AdSoyad);

                ws.Cell(satir, 2).Value = oncekiSayisi + i + 1;
                ws.Cell(satir, 3).Value = ad;
                ws.Cell(satir, 4).Value = soyad;

                var kimlik = o.TcKimlikNo ?? string.Empty;
                // 99 ile başlayanlar yabancı uyrukludur; uyruk bilgisi yazılır.
                ws.Cell(satir, 5).Value =
                    kimlik.StartsWith("99") && !string.IsNullOrWhiteSpace(o.Uyruk)
                        ? $"{kimlik}\n{o.Uyruk}"
                        : kimlik;
                ws.Cell(satir, 5).Style.Alignment.WrapText = true;

                ws.Cell(satir, 6).Value = o.DogumTarihi.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
                ws.Cell(satir, 7).Value = SaglikRakami(o.SaglikYardimiDurumu);

                ws.Cell(satir, 8).Value = b.StajBaslangic?.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) ?? "";
                ws.Cell(satir, 9).Value = b.StajBitis?.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) ?? "";
                ws.Cell(satir, 10).Value = b.StajGunSayisi?.ToString() ?? "";
                ws.Cell(satir, 11).Value = DevamEtmedigiGunler(b);
                ws.Cell(satir, 12).Value = "H"; // Yurtdışı stajı: sistem şu an yalnızca yurtiçi varsayar.
                var firmaAdi = string.IsNullOrWhiteSpace(b.FirmaAdi)
                    ? FirmaBilgisiOkuyucu.Ad(b.OcrMetni) : b.FirmaAdi;
                var firmaAdresi = FirmaBilgisiOkuyucu.Adres(b.OcrMetni);
                ws.Cell(satir, 13).Value = string.Join("\n",
                    new[] { firmaAdi, firmaAdresi }.Where(x => !string.IsNullOrWhiteSpace(x)));
                ws.Cell(satir, 13).Style.Alignment.WrapText = true;
            }

            ws.Cell("C27").Value = "Tarih : " + DateTime.Now.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
            ws.Cell("C29").Value = "Adı-Soyadı: " + duzenleyen;
        }

        // Staj aralığında seçili günlere denk gelen resmî tatiller
        internal static string DevamEtmedigiGunler(Ek16Belge b)
        {
            if (!b.StajBaslangic.HasValue || !b.StajBitis.HasValue) return "";

            var secim = b.SecilenGunler();
            if (secim.Count == 0) return "";

            var liste = new List<string>();
            for (var gun = b.StajBaslangic.Value.Date; gun <= b.StajBitis.Value.Date; gun = gun.AddDays(1))
            {
                if (secim.Contains(gun.DayOfWeek) &&
                    ResmiTatilService.TatilGunleri(gun.Year).Contains(gun))
                {
                    liste.Add(gun.ToString("dd.MM", CultureInfo.InvariantCulture));
                }
            }

            return string.Join(", ", liste);
        }

        // Soyad: son sözcük; ad: öncekiler
        private static (string Ad, string Soyad) AdSoyadAyir(string adSoyad)
        {
            var parcalar = (adSoyad ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parcalar.Length == 0) return ("", "");
            if (parcalar.Length == 1) return (parcalar[0].ToUpper(Tr), "");

            return (
                string.Join(" ", parcalar.Take(parcalar.Length - 1)).ToUpper(Tr),
                parcalar[^1].ToUpper(Tr));
        }

        // "Yazılım Mühendisliği" -> "YAZILIM MÜHENDİSLİĞİ"
        private static string BolumAdi(string bolum) => (bolum ?? "").Trim().ToUpper(Tr);

        // Veri setindeki teslim yılı (2026-2027) varsa onu kullanır.
        private static string OgretimYili(Ogrenci o, Ek16Belge b)
        {
            var m = Regex.Match(o.TeslimYili ?? "", @"(20\d{2})\s*[-–/]\s*(20\d{2})");
            if (m.Success) return $"{m.Groups[1].Value}-{m.Groups[2].Value}";

            var yil = (b.StajBaslangic ?? DateTime.Now).Year;
            return $"{yil}-{yil + 1}";
        }

        // Ek-16'da işaretlenen sağlık yardımı rakamı (1-6)
        internal static string SaglikRakami(string? durum)
        {
            var m = Regex.Match(durum ?? "", @"[1-6]");
            return m.Success ? m.Value : (durum ?? "");
        }
    }
}
