using TesseractOCR;
using TesseractOCR.Enums;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using StajEvrakDogrulama.Data;
using StajEvrakDogrulama.Models;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using DocumentFormat.OpenXml.Packaging;

namespace StajEvrakDogrulama.Services
{
    public sealed class Ek16KontrolService
    {
        private readonly VeritabaniBaglami _db;
        private readonly IWebHostEnvironment _env;

        private static readonly string[] IzinliUzantilar =
        {
            ".pdf",
            ".doc",
            ".docx",
            ".jpg",
            ".jpeg",
            ".png"
        };

        public Ek16KontrolService(VeritabaniBaglami db, IWebHostEnvironment env)
        {
            _db = db;
            _env = env;
        }

        public async Task KontrolEt(int belgeId)
        {
            var belge = await _db.Ek16Belgeler
                .FirstOrDefaultAsync(x => x.Id == belgeId);

            if (belge == null)
                return;

            belge.Durum = "İnceleniyor";
            belge.KontrolRaporu = string.Empty;

            // Önceki kontrol sonuçlarını sıfırla.
            belge.FormatKontrolu = false;
            belge.OgrenciBilgileriKontrolu = false;
            belge.TcKimlikKontrolu = false;
            belge.IletisimBilgileriKontrolu = false;
            belge.TarihKontrolu = false;
            belge.StajGunKontrolu = false;
            belge.ImzaKontrolu = false;
            belge.KaseKontrolu = false;
            belge.BosAlanKontrolu = false;
            // Belgeden okunan bilgileri de sıfırla.
            belge.StajBaslangic = null;
            belge.StajBitis = null;
            belge.StajGunSayisi = null;
            belge.MuhendisSayisi = null;
            belge.OcrMetni = string.Empty;

            var rapor = new List<string>();

            // =====================================================
            // 1. BELGEYE AİT ÖĞRENCİYİ BUL
            // =====================================================

            var ogrenci = await _db.Ogrenciler
                .FirstOrDefaultAsync(x => x.Id == belge.OgrenciId);

            if (ogrenci == null)
            {
                belge.Durum = "Hatalı/Eksik";

                belge.KontrolRaporu =
                    "Öğrenci bilgileri veritabanında bulunamadı.";

                await _db.SaveChangesAsync();

                return;
            }

            // =====================================================
            // 2. FORMAT KONTROLÜ
            // =====================================================

            belge.FormatKontrolu =
                FormatKontrol(belge.DosyaTuru);

            rapor.Add(
                belge.FormatKontrolu
                    ? "Dosya formatı geçerli."
                    : "Dosya formatı geçersiz.");

            if (!belge.FormatKontrolu)
            {
                belge.Durum = "Hatalı/Eksik";

                belge.KontrolRaporu =
                    string.Join(
                        Environment.NewLine,
                        rapor);

                await _db.SaveChangesAsync();

                return;
            }

            // =====================================================
            // 4. PDF DOSYA YOLUNU BUL
            // =====================================================

            var fizikselYol = BelgeDosyaDeposu.Yol(_env, belge.DosyaYolu);
            await BelgeDosyaDeposu.DiskeYazAsync(_env, _db, belge);
            if (!File.Exists(fizikselYol))
            {
                rapor.Add(
                    "PDF dosyası sunucuda bulunamadı.");

                belge.Durum = "Hatalı/Eksik";

                belge.KontrolRaporu =
                    string.Join(
                        Environment.NewLine,
                        rapor);

                await _db.SaveChangesAsync();

                return;
            }

            // =====================================================
            // 5. PDF METNİNİ OKU
            // =====================================================

            string hamMetin;

            try
            {
                hamMetin =
                    belge.DosyaTuru.Equals(
                        ".pdf",
                        StringComparison.OrdinalIgnoreCase)
                        ? PdfMetniniOku(fizikselYol)
                        : belge.DosyaTuru.Equals(
                            ".docx",
                            StringComparison.OrdinalIgnoreCase)
                            ? DocxMetniniOku(fizikselYol)
                            : belge.DosyaTuru.Equals(".doc", StringComparison.OrdinalIgnoreCase)
                                ? await DocMetniniOkuAsync(fizikselYol)
                                : ResimMetniniOku(fizikselYol);
            }
            catch
            {
                rapor.Add(
                    "Dosya okunamadı. Dosyanın bozuk veya şifreli olmadığını kontrol edin. " +
                    "DOC dosyaları için LibreOffice gereklidir.");

                belge.Durum = "Hatalı/Eksik";

                belge.KontrolRaporu =
                    string.Join(
                        Environment.NewLine,
                        rapor);

                await _db.SaveChangesAsync();

                return;
            }

            if (string.IsNullOrWhiteSpace(hamMetin))
            {
                rapor.Add(
                    "PDF içerisinde okunabilir metin bulunamadı. " +
                    "Taranmış belge olabilir.");

                belge.Durum = "İnceleniyor";

                belge.KontrolRaporu =
                    string.Join(
                        Environment.NewLine,
                        rapor);

                await _db.SaveChangesAsync();

                return;
            }
            belge.OcrMetni =
                hamMetin.Length > 20000
                    ? hamMetin.Substring(0, 20000)
                    : hamMetin;
            // PDF'deki boşluk, satır sonu ve özel karakterleri
            // kaldırılmış arama metni.
            var metin =
                AramaMetnineDonustur(hamMetin);

            rapor.Add(
                "Belge metni başarıyla okundu.");

            // =====================================================
            // 6. AD SOYAD
            // =====================================================

            var pdfAdSoyad =
                DegeriBul(
                    hamMetin,
                    ogrenci.AdSoyad,
                    "ADISOYADI",
                    "ADSOYAD",
                    "ADI SOYADI");

            var adSoyadEslesiyor =
                EslesiyorMu(
                    pdfAdSoyad,
                    ogrenci.AdSoyad);

            rapor.Add(
                adSoyadEslesiyor
                    ? "Ad Soyad bilgisi bulundu ve eşleşiyor."
                    : $"Ad Soyad bulunamadı veya eşleşmiyor. " +
                      $"Belge: '{pdfAdSoyad}' | " +
                      $"Veritabanı: '{ogrenci.AdSoyad}'");

            // =====================================================
            // 7. ÖĞRENCİ NUMARASI
            // =====================================================

            var pdfOgrenciNo =
                DegeriBul(
                    hamMetin,
                    ogrenci.OgrenciNo,
                    "OGRENCINUMARASI",
                    "OGRENCINO",
                    "OKULNO");

            var ogrenciNoEslesiyor =
                EslesiyorMu(
                    pdfOgrenciNo,
                    ogrenci.OgrenciNo);

            rapor.Add(
                ogrenciNoEslesiyor
                    ? "Öğrenci numarası bulundu ve eşleşiyor."
                    : $"Öğrenci numarası bulunamadı veya eşleşmiyor. " +
                      $"Belge: '{pdfOgrenciNo}' | " +
                      $"Veritabanı: '{ogrenci.OgrenciNo}'");

            belge.OgrenciBilgileriKontrolu =
                adSoyadEslesiyor &&
                ogrenciNoEslesiyor;

            // =====================================================
            // 8. TC KİMLİK NUMARASI
            // =====================================================

            var pdfTc =
                DegeriBul(
                    hamMetin,
                    ogrenci.TcKimlikNo,
                    "TCKIMLIKNOUYRUGU",
                    "TCKIMLIKNO",
                    "TCKIMLIKNUMARASI",
                    "TCKIMLIK");

            var tcEslesiyor =
                EslesiyorMu(
                    pdfTc,
                    ogrenci.TcKimlikNo);

            var tcFormat = AlanFormatKontrolleri.KimlikNo(pdfTc, ogrenci.Uyruk);
            rapor.Add("Kimlik biçimi: " + tcFormat.Mesaj);

            belge.TcKimlikKontrolu =
                tcEslesiyor && tcFormat.Uygun;

            rapor.Add(
                tcEslesiyor
                    ? "TC Kimlik Numarası bulundu ve eşleşiyor."
                    : $"TC Kimlik Numarası bulunamadı veya eşleşmiyor. " +
                      $"Belge: '{pdfTc}' | " +
                      $"Veritabanı: '{ogrenci.TcKimlikNo}'");

            // =====================================================
            // 9. E-POSTA
            // =====================================================

            var pdfEposta =
                EpostaBul(
                    hamMetin,
                    metin,
                    ogrenci.Eposta);

            var epostaEslesiyor =
                EpostaEslesiyorMu(
                    pdfEposta,
                    ogrenci.Eposta);

            rapor.Add(
                epostaEslesiyor
                    ? "E-posta adresi bulundu ve eşleşiyor."
                    : $"E-posta bulunamadı veya eşleşmiyor. " +
                      $"Belge: '{pdfEposta}' | " +
                      $"Veritabanı: '{ogrenci.Eposta}'");

            // =====================================================
            // 10. TELEFON
            // =====================================================

            var pdfTelefon =
                TelefonBul(
                    hamMetin,
                    metin,
                    ogrenci.TelefonNo);

            var telefonEslesiyor =
                TelefonEslesiyorMu(
                    pdfTelefon,
                    ogrenci.TelefonNo);

            rapor.Add(
                telefonEslesiyor
                    ? "Telefon numarası bulundu ve eşleşiyor."
                    : $"Telefon numarası bulunamadı veya eşleşmiyor. " +
                      $"Belge: '{pdfTelefon}' | " +
                      $"Veritabanı: '{ogrenci.TelefonNo}'");

            // =====================================================
            // 11. İKAMETGÂH ADRESİ
            // =====================================================

            /*
             * PDF'nin gerçek yapısı:
             *
             * IKAMETGAHADRESI
             * SAĞLIKYARDIMSTATUSU
             *
             * Yani adres alanı boşsa iki etiket arasında
             * hiçbir veri bulunmuyor.
             *
             * Burada artık genel "ADRES" araması yapılmıyor.
             * Böylece SAĞLIKYARDIMSTATUSU metni adres olarak
             * alınmıyor.
             */

            var pdfAdres =
                AlanArasindanDegerBul(
                    metin,
                    "IKAMETGAHADRESI",
                    "SAGLIKYARDIMSTATUSU");

            var adresEslesiyor =
                EslesiyorMu(
                    pdfAdres,
                    ogrenci.IkametgahAdresi);

            rapor.Add(
                adresEslesiyor
                    ? "İkametgâh adresi bulundu ve eşleşiyor."
                    : string.IsNullOrWhiteSpace(pdfAdres)
                        ? "Belgede ikametgâh adresi boş."
                        : $"İkametgâh adresi bulunamadı veya eşleşmiyor. " +
                          $"Belge: '{pdfAdres}' | " +
                          $"Veritabanı: '{ogrenci.IkametgahAdresi}'");

            var epostaFormat = AlanFormatKontrolleri.Eposta(pdfEposta);
            var telefonFormat = AlanFormatKontrolleri.Telefon(HamTelefonBul(hamMetin, pdfTelefon));
            var adresFormat = AlanFormatKontrolleri.Adres(AdresiHamMetindenBul(hamMetin, pdfAdres));

            rapor.Add("E-posta biçimi: " + epostaFormat.Mesaj);
            rapor.Add("Telefon biçimi: " + telefonFormat.Mesaj);
            rapor.Add("Adres biçimi: " + adresFormat.Mesaj);

            var epostaVeTelefonVar =
                !string.IsNullOrWhiteSpace(pdfEposta) &&
                !string.IsNullOrWhiteSpace(pdfTelefon);

            if (!epostaVeTelefonVar)
                rapor.Add("E-posta ve telefon ikisi birden bulunmalıdır.");

            belge.IletisimBilgileriKontrolu =
                epostaEslesiyor &&
                telefonEslesiyor &&
                adresEslesiyor &&
                epostaFormat.Uygun &&
                telefonFormat.Uygun &&
                adresFormat.Uygun &&
                epostaVeTelefonVar;

            // =====================================================
            // 12. STAJ BAŞLANGIÇ TARİHİ
            // =====================================================

            var pdfBaslangic =
                EtiketSonrasiRegex(
                    metin,
                    new[]
                    {
                        "STAJBASLAMATARIHI",
                        "STAJBASLANGICTARIHI",
                        "STAJBASLANGIC"
                    },
                    @"\d{1,2}[./]\d{1,2}[./]\d{4}");

            // =====================================================
            // 13. STAJ BİTİŞ TARİHİ
            // =====================================================

            var pdfBitis =
                EtiketSonrasiRegex(
                    metin,
                    new[]
                    {
                        "STAJBITISTARIHI",
                        "STAJBITIS"
                    },
                    @"\d{1,2}[./]\d{1,2}[./]\d{4}");

            var baslangicGecerli =
                TarihCevir(
                    pdfBaslangic,
                    out var baslangicTarihi);

            var bitisGecerli =
                TarihCevir(
                    pdfBitis,
                    out var bitisTarihi);

            var tarihlerGecerli =
                baslangicGecerli &&
                bitisGecerli &&
                baslangicTarihi <= bitisTarihi;

            rapor.Add(
                tarihlerGecerli
                    ? $"Staj tarihleri bulundu: {pdfBaslangic} - {pdfBitis}"
                    : $"Staj tarihleri bulunamadı veya geçersiz. " +
                    $"Başlangıç: '{pdfBaslangic}', Bitiş: '{pdfBitis}'");

            if (tarihlerGecerli)
            {
                belge.StajBaslangic = baslangicTarihi;
                belge.StajBitis = bitisTarihi;

                // Teslim tarihi: staj başlangıcından en az 30 gün önce
                var enGecTeslim = baslangicTarihi.Date.AddDays(-30);
                var teslimUygun = belge.YuklenmeTarihi.Date <= enGecTeslim;

                if (teslimUygun)
                {
                    rapor.Add("Teslim tarihi uygun: belge staj başlangıcından en az 30 gün önce teslim edildi.");
                }
                else
                {
                    var onerilenBaslangic = belge.YuklenmeTarihi.Date.AddDays(30);

                    rapor.Add(
                        "Teslim tarihi uygun değil: belge staj başlangıcından en az 30 gün önce " +
                        $"teslim edilmelidir. Bu başlangıç tarihi için en geç {enGecTeslim:dd.MM.yyyy} " +
                        "tarihinde teslim edilmeliydi. Bugün teslim edilirse önerilen en erken " +
                        $"staj başlangıcı: {onerilenBaslangic:dd.MM.yyyy}.");
                }

                // Öğretim yılı / yarıyıl tutarlılığı
                var yariyilEslesme = Regex.Match(
                    hamMetin,
                    @"(?<y1>20\d{2})\s*[-–/]\s*(?<y2>20\d{2})\s*(?<donem>G[üu]z|Bahar)",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

                var ogretimYiliUygun = false;

                if (!yariyilEslesme.Success)
                {
                    rapor.Add("Öğretim yılı / yarıyıl bilgisi bulunamadı. Belgede '2025-2026 Bahar' biçiminde yazılmalıdır.");
                }
                else
                {
                    var y1 = int.Parse(yariyilEslesme.Groups["y1"].Value);
                    var y2 = int.Parse(yariyilEslesme.Groups["y2"].Value);

                    var ardisik = y2 == y1 + 1;
                    var tarihlerYilIcinde =
                        baslangicTarihi >= new DateTime(y1, 9, 1) &&
                        bitisTarihi <= new DateTime(y2, 8, 31);

                    // Dönem sınırları Eylül–Ocak ve Şubat–Ağustos olarak kabul edilir.
                    var bahar = yariyilEslesme.Groups["donem"].Value.Equals("Bahar", StringComparison.OrdinalIgnoreCase);
                    var donemBaslangici = bahar ? new DateTime(y2, 2, 1) : new DateTime(y1, 9, 1);
                    var donemBitisi = bahar ? new DateTime(y2, 8, 31) : new DateTime(y2, 1, 31);
                    var donemUygun = baslangicTarihi >= donemBaslangici && bitisTarihi <= donemBitisi;
                    ogretimYiliUygun = ardisik && tarihlerYilIcinde && donemUygun;

                    if (!ardisik)
                        rapor.Add($"Öğretim yılı ardışık yıllardan oluşmuyor: {y1}-{y2}.");
                    else if (!tarihlerYilIcinde)
                        rapor.Add($"Staj tarihleri {y1}-{y2} öğretim yılı ile uyumlu değil.");
                    else if (!donemUygun)
                        rapor.Add($"Staj tarihleri {yariyilEslesme.Groups["donem"].Value} yarıyılı ile uyumlu değil.");
                    else
                        rapor.Add($"Öğretim yılı / yarıyıl tutarlı: {y1}-{y2} {yariyilEslesme.Groups["donem"].Value}");
                }

                belge.TarihKontrolu = teslimUygun && ogretimYiliUygun;
            }
            else
            {
                belge.TarihKontrolu = false;
            }
             
            // =====================================================
            // 14. STAJ GÜN SAYISI
            // =====================================================

            /*
             * PDF'de gerçek metin:
             *
             * STAJGÜNSAYISI30
             *
             * Normalize edilmiş metinde:
             *
             * STAJGUNSAYISI30
             *
             * Bu nedenle etiketten hemen sonraki sayı alınır.
             */

            var pdfGunSayisi =
                StajGunSayisiBul(metin, hamMetin);

            var gunSayisiGecerli =
                int.TryParse(
                    pdfGunSayisi,
                    out var gunSayisi) &&
                gunSayisi > 0;

            rapor.Add(
                gunSayisiGecerli
                    ? $"Staj gün sayısı bulundu: {gunSayisi}"
                    : "Staj gün sayısı bulunamadı veya geçersiz.");

            if (gunSayisiGecerli)
                belge.StajGunSayisi = gunSayisi;

            // Öğrencinin seçtiği günler + tarih aralığı - resmî tatiller,
            // belgedeki gün sayısıyla karşılaştırılır.
            var secilenGunler = belge.SecilenGunler();
            var gunKarsilastirmaUygun = false;

            if (!gunSayisiGecerli || !tarihlerGecerli)
            {
                rapor.Add("Staj gün sayısı karşılaştırması yapılamadı (tarih veya gün sayısı okunamadı).");
            }
            else if (secilenGunler.Count == 0)
            {
                rapor.Add("Haftalık staj günleri seçilmediği için gün sayısı hesaplanamadı. " +
                        "Lütfen staj günlerini seçip belgeyi yeniden yükleyin.");
            }
            else
            {
                var hesaplanan = ResmiTatilService.StajGunuHesapla(
                    baslangicTarihi, bitisTarihi, secilenGunler);

                gunKarsilastirmaUygun = hesaplanan == gunSayisi;

                var gunAdlari = string.Join(",",
                    secilenGunler.Select(g =>
                        CultureInfo.GetCultureInfo("tr-TR").DateTimeFormat.GetDayName(g)));

                rapor.Add(
                    gunKarsilastirmaUygun
                        ? $"Staj gün sayısı doğrulandı: {hesaplanan} gün ({gunAdlari}; resmî tatiller hariç)."
                        : $"Staj gün sayısı uyuşmuyor. Belgede: {gunSayisi}, hesaplanan: {hesaplanan} " +
                        $"({gunAdlari}; {baslangicTarihi:dd.MM.yyyy} - {bitisTarihi:dd.MM.yyyy}, " +
                        "resmî tatiller hariç).");
            }

            belge.StajGunKontrolu = gunSayisiGecerli && gunKarsilastirmaUygun;

            // Mühendis sayısı
            belge.MuhendisSayisi = null;
            var muhendisEslesme = Regex.Match(hamMetin,
                @"M\w{1,2}HEND[İIıi]S\s*SAY[İIıi]S[İIıi]\s*[:.\-]?\s*(\d{1,3})(?!\d)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

            var muhendisMetni = muhendisEslesme.Success ? muhendisEslesme.Groups[1].Value : string.Empty;

            if (muhendisMetni.Length == 0)
            {
                // Yedek: harf/satır düzeni farklıysa normalleştirilmiş metinde ara.
                var yedek = Regex.Match(metin, @"MUHENDISSAYISI[^0-9]{0,40}?(\d{1,3})(?!\d)");
                if (yedek.Success) muhendisMetni = yedek.Groups[1].Value;
            }
            var muhendisSayisiBulundu = int.TryParse(muhendisMetni, out var muhendisSayisi);
            var muhendisUygun = false;

            if (!muhendisSayisiBulundu)
            {
                rapor.Add("Mühendis sayısı bulunamadı.");
            }
            else if (muhendisSayisi < 1)
            {
                rapor.Add($"Mühendis sayısı en az 1 olmalıdır. Belgede: {muhendisSayisi}");
            }
            else
            {
                belge.MuhendisSayisi = muhendisSayisi;
                muhendisUygun = true;

                rapor.Add($"Mühendis sayısı: {muhendisSayisi}");

                if (muhendisSayisi < 5)
                    rapor.Add("UYARI: Mühendis sayısı 5'in altında. Lütfen mühendisin mezun olduğu bölümü belirtin.");
            }
            // =====================================================
            // 15. İMZA
            // =====================================================

            var gorsel = belge.DosyaTuru.ToLowerInvariant() is ".pdf" or ".jpg" or ".jpeg" or ".png"
                ? Ek16GorselAlanKontrolu.KontrolEt(fizikselYol, belge.DosyaTuru)
                : belge.DosyaTuru.Equals(".docx", StringComparison.OrdinalIgnoreCase)
                    ? Ek16DocxOkuyucu.GorseliKontrolEt(fizikselYol)
                    : new Ek16GorselAlanKontrolu.Sonuc(null, null, "Word belgesinde imza ve kaşe için görsel kontrol gerekli.");
            belge.ImzaKontrolu = false;
            rapor.Add(gorsel.Mesaj);

            // =====================================================
            // 16. KAŞE
            // =====================================================

            belge.KaseKontrolu = false;

            if (gorsel.ImzaVar == false || gorsel.KaseVar == false)
            {
                rapor.Add("İşaretlenmiş imza veya kaşe alanı boş görünüyor. Belge düzeltilmelidir.");
            }

            // =====================================================
            // 16.1 ONAY ALANLARI (Doküman 6.4)
            // =====================================================

            var onayAlanlariUygun = true;

            // Öğrenci ve staj danışmanı onay kısmı BOŞ olmalı.
            var onayKalintisi = OnayAlaniDoluMu(hamMetin);
            if (onayKalintisi)
            {
                onayAlanlariUygun = false;
                rapor.Add(
                    "Öğrenci onayı / staj danışmanı onayı bölümü boş olmalıdır; " +
                    "bu bölümde yazı bulundu.");
            }
            else
            {
                rapor.Add("Öğrenci onayı ve staj danışmanı onayı bölümleri boş (beklenen durum).");
            }

            // İşveren bölümü: e-posta + telefon otomatik aranır,
            // ad soyad / görev / imza / kaşe görsel kontrole bırakılır.
            var isverenEposta =
                Regex.Matches(hamMetin,
                        @"[A-Z0-9._%+\-]+[ \t]*@[ \t]*[A-Z0-9\-]+(?:[ \t]*\.[ \t]*[A-Z0-9\-]+)+",
                        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
                    .Select(m => Regex.Replace(m.Value, @"\s+", ""))
                    .FirstOrDefault(e => !EpostaEslesiyorMu(e, ogrenci.Eposta));

            if (string.IsNullOrWhiteSpace(isverenEposta))
            {
                // Yedek: e-posta satıra bölünmüşse '@' sayısına bak (öğrencinin kendi e-postası hariç).
                var ogrEposta = AramaMetnineDonustur(ogrenci.Eposta);
                var digerAdet = metin.Count(c => c == '@')
                    - (ogrEposta.Length > 0 && metin.Contains(ogrEposta) ? 1 : 0);
                if (digerAdet > 0) isverenEposta = "belgede başka e-posta bulundu";
            }
            var telefonlar =
                Regex.Matches(hamMetin, @"(?<!\d)(?:\+?\s*90[\s-]*|0)?[2-5](?:[\s-]*\d){9}(?!\d)")
                    .Select(m => m.Value.TrimStart('0'))
                    .Distinct()
                    .Where(t => !TelefonEslesiyorMu(t, ogrenci.TelefonNo))
                    .ToList();

            var isverenAlanlari = IsverenMetinAlanlariDoluMu(hamMetin);
            if (string.IsNullOrWhiteSpace(isverenEposta) || telefonlar.Count == 0 || !isverenAlanlari)
            {
                onayAlanlariUygun = false;
                rapor.Add(
                    "İşveren bölümü eksik görünüyor (ad soyad, görev/ünvan, e-posta veya telefon okunamadı). " +
                    "Ad soyad, görev/ünvan, imza ve kaşe de dolu olmalıdır. " +
                    $"[Ayrıntı: e-posta={(string.IsNullOrWhiteSpace(isverenEposta) ? "yok" : "var")}, " +
                    $"telefon={telefonlar.Count}, ad-görev={(isverenAlanlari ? "tamam" : "okunamadı")}]");
                                    }
            else
            {
                rapor.Add(
                    $"İşveren bölümünde e-posta ({isverenEposta}) ve telefon bulundu. " +
                    "İmza ve kaşenin geçerliliği yönetici tarafından görsel kontrol edilecek.");
            }

            // =====================================================
            // 17. BOŞ ALAN KONTROLÜ
            // =====================================================

            belge.BosAlanKontrolu =
                !string.IsNullOrWhiteSpace(pdfAdSoyad) &&
                !string.IsNullOrWhiteSpace(pdfOgrenciNo) &&
                !string.IsNullOrWhiteSpace(pdfTc) &&
                !string.IsNullOrWhiteSpace(pdfEposta) &&
                !string.IsNullOrWhiteSpace(pdfTelefon) &&
                !string.IsNullOrWhiteSpace(pdfAdres) &&
                tarihlerGecerli &&
                gunSayisiGecerli &&
                onayAlanlariUygun &&
                gorsel.ImzaVar != false && gorsel.KaseVar != false;

            /*
             * Burada adres PDF'de gerçekten boşsa,
             * zorunlu alan kontrolü başarısız olacaktır.
             *
             * Bu beklenen davranıştır.
             */

            rapor.Add(
                belge.BosAlanKontrolu
                    ? "Zorunlu metin alanları bulundu."
                    : "Zorunlu alanlardan en az biri boş veya okunamadı.");

            // =====================================================
            // 18. SON DURUM
            // =====================================================

            var otomatikKontrollerBasarili =
                belge.FormatKontrolu &&
                belge.OgrenciBilgileriKontrolu &&
                belge.TcKimlikKontrolu &&
                belge.IletisimBilgileriKontrolu &&
                belge.TarihKontrolu &&
                belge.StajGunKontrolu &&
                belge.BosAlanKontrolu &&
                muhendisUygun ;

            if (!otomatikKontrollerBasarili)
            {
                belge.Durum =
                    "Hatalı/Eksik";

                rapor.Add(
                    "Belgede hatalı veya eksik alanlar bulundu. " +
                    "Öğrencinin belgeyi düzeltmesi gerekiyor.");
            }
            else
            {
                // İmza ve kaşe otomatik olarak doğrulanamadığı için
                // burada doğrudan "Onaylandı" vermiyoruz.
                belge.Durum =
                    "İnceleniyor";

                rapor.Add(
                    "Otomatik metin kontrolleri başarılı. " +
                    "İmza ve kaşe için yönetici kontrolü bekleniyor.");
            }

            belge.KontrolRaporu =
                string.Join(
                    Environment.NewLine,
                    rapor);

            await _db.SaveChangesAsync();
        }

        // =========================================================
        // PDF METNİNİ OKU
        // =========================================================

        private static string PdfMetniniOku(string dosyaYolu)
        {
            var sb = new StringBuilder();

            using var document = PdfDocument.Open(dosyaYolu);

            var sayfaMetinleri = document.GetPages().Select(p => ContentOrderTextExtractor.GetText(p)).ToArray();
            if (sayfaMetinleri.All(t => !string.IsNullOrWhiteSpace(t)))
                return string.Join(Environment.NewLine, sayfaMetinleri);

            // Metin yoksa taranmış PDF sayfalarını OCR ile oku.
            var tessdataYolu = Path.Combine(
                AppContext.BaseDirectory,
                "tessdata");

            using var engine = new Engine(
                tessdataYolu,
                "tur+eng",
                EngineMode.Default);

            using var pdfStream = File.OpenRead(dosyaYolu);

            sb.Clear();

            for (var sayfaNo = 0; sayfaNo < document.NumberOfPages; sayfaNo++)
            {
                if (!string.IsNullOrWhiteSpace(sayfaMetinleri[sayfaNo]))
                {
                    sb.AppendLine(sayfaMetinleri[sayfaNo]);
                    continue;
                }
                var geciciResimYolu = Path.Combine(
                    Path.GetTempPath(),
                    $"{Guid.NewGuid():N}.png");

                try
                {
                    pdfStream.Position = 0;
                    
                    if (!OperatingSystem.IsWindows() &&
                        !OperatingSystem.IsMacOS() &&
                        !OperatingSystem.IsLinux())
                    {
                        throw new PlatformNotSupportedException("Taranmış PDF OCR bu işletim sisteminde desteklenmiyor.");
                    }
                    PDFtoImage.Conversion.SavePng(
                    imageFilename: geciciResimYolu,
                    pdfStream: pdfStream,
                    page: sayfaNo,
                    options: new PDFtoImage.RenderOptions(Dpi: 300));

                    using var image =
                        TesseractOCR.Pix.Image.LoadFromFile(geciciResimYolu);

                    using var ocrSayfasi = engine.Process(image);

                    sb.AppendLine(ocrSayfasi.Text);
                }
                finally
                {
                    if (File.Exists(geciciResimYolu))
                    {
                        File.Delete(geciciResimYolu);
                    }
                }
            }
        

            return sb.ToString();
        }

        private static string DocxMetniniOku(string dosyaYolu)
        {
            using var document = WordprocessingDocument.Open(dosyaYolu, false);

            var body = document.MainDocumentPart?.Document?.Body;
            return body == null ? string.Empty : Ek16DocxOkuyucu.MetniOku(body);
        }

        private static async Task<string> DocMetniniOkuAsync(string dosyaYolu)
        {
            var klasor = Directory.CreateTempSubdirectory("staj-doc-").FullName;
            try
            {
                var girdi = Path.Combine(klasor, "belge.doc");
                File.Copy(dosyaYolu, girdi);
                var profil = new Uri(Path.Combine(klasor, "profil") + Path.DirectorySeparatorChar);
                var program = Environment.GetEnvironmentVariable("STAJ_SOFFICE");
                if (string.IsNullOrWhiteSpace(program))
                {
                    var windowsYolu = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                        "LibreOffice", "program", "soffice.exe");
                    program = File.Exists(windowsYolu) ? windowsYolu : "soffice";
                }

                var ayar = new System.Diagnostics.ProcessStartInfo(program)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                foreach (var arg in new[]
                {
                    "-env:UserInstallation=" + profil.AbsoluteUri,
                    "--headless", "--convert-to", "docx", "--outdir", klasor, girdi
                })
                    ayar.ArgumentList.Add(arg);

                using var process = System.Diagnostics.Process.Start(ayar)
                    ?? throw new IOException("LibreOffice başlatılamadı.");
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
                try
                {
                    await process.WaitForExitAsync(timeout.Token);
                }
                catch (OperationCanceledException)
                {
                    process.Kill(entireProcessTree: true);
                    throw new TimeoutException("DOC dönüştürme süresi aşıldı.");
                }
                var cikti = Path.Combine(klasor, "belge.docx");
                if (process.ExitCode != 0 || !File.Exists(cikti))
                    throw new IOException("DOC dosyası dönüştürülemedi.");
                return DocxMetniniOku(cikti);
            }
            finally
            {
                try { Directory.Delete(klasor, recursive: true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        private static readonly IGorselMetinOkuyucu GorselOkuyucu = new GeminiOkuyucu();
        private static string ResimMetniniOku(string dosyaYolu)
        {
            var hazirYol = ResimiOcrIcinHazirla(dosyaYolu);

            try
            {
                // El yazısı destekli API anahtarı varsa önce onu dene.
                var apiMetni = GorselOkuyucu.Oku(hazirYol);
                if (!string.IsNullOrWhiteSpace(apiMetni))
                    return apiMetni;
                var tessdataYolu = Path.Combine(AppContext.BaseDirectory, "tessdata");

                using var engine = new Engine(tessdataYolu, "tur+eng", EngineMode.Default);
                using var image = TesseractOCR.Pix.Image.LoadFromFile(hazirYol);
                using var page = engine.Process(image);

                return page.Text;
            }
            finally
            {
                if (hazirYol != dosyaYolu)
                {
                    try { File.Delete(hazirYol); } catch (IOException) { }
                }
            }
        }

        // Ekran görüntülerindeki koyu kenarları atar, küçük belgeyi OCR için büyütür.
        private static string ResimiOcrIcinHazirla(string dosyaYolu)
        {
            using var kaynak = SkiaSharp.SKBitmap.Decode(dosyaYolu);
            if (kaynak == null) return dosyaYolu;

            // Açık renkli (sayfa) sütunlarının sınırlarını bul.
            int sol = kaynak.Width, sag = -1;
            for (int x = 0; x < kaynak.Width; x += 2)
            {
                int acik = 0, toplam = 0;
                for (int y = 0; y < kaynak.Height; y += 4)
                {
                    var p = kaynak.GetPixel(x, y);
                    if ((p.Red + p.Green + p.Blue) / 3 > 200) acik++;
                    toplam++;
                }
                if (acik > toplam * 0.5)
                {
                    if (x < sol) sol = x;
                    sag = x;
                }
            }

            // Sayfa bulunamazsa tüm görüntüyü kullan.
            if (sag < 0 || sag - sol < kaynak.Width / 5)
            {
                sol = 0;
                sag = kaynak.Width - 1;
            }

            int genislik = sag - sol + 1;
            using var kirpilmis = new SkiaSharp.SKBitmap();
            if (!kaynak.ExtractSubset(kirpilmis, new SkiaSharp.SKRectI(sol, 0, sag + 1, kaynak.Height)))
                return dosyaYolu;

            // Genişlik 2400 pikselden küçükse büyüt.
            float olcek = genislik < 2400 ? 2400f / genislik : 1f;
            var hedefBilgi = new SkiaSharp.SKImageInfo(
                (int)(kirpilmis.Width * olcek), (int)(kirpilmis.Height * olcek));

            using var sonuc = olcek > 1f
                ? kirpilmis.Resize(hedefBilgi, new SkiaSharp.SKSamplingOptions(
                    SkiaSharp.SKFilterMode.Linear, SkiaSharp.SKMipmapMode.Linear))
                : kirpilmis.Copy();
            if (sonuc == null) return dosyaYolu;

            var cikis = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.png");
            using var img = SkiaSharp.SKImage.FromBitmap(sonuc);
            using var veri = img.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(cikis, veri.ToArray());
            return cikis;
        } 

        // =========================================================
        // ARAMA METNİNE DÖNÜŞTÜR
        // =========================================================

        private static string AramaMetnineDonustur(
            string metin)
        {
            if (string.IsNullOrWhiteSpace(metin))
                return string.Empty;

            var sonuc =
                metin
                    .ToUpperInvariant()
                    .Replace('İ', 'I')
                    .Replace('ı', 'I')
                    .Replace('Ş', 'S')
                    .Replace('Ğ', 'G')
                    .Replace('Ü', 'U')
                    .Replace('Ö', 'O')
                    .Replace('Ç', 'C')
                    .Replace('Â', 'A');

            return Regex.Replace(
                sonuc,
                @"[^A-Z0-9./@_-]",
                "");
        }

        // =========================================================
        // GENEL DEĞER BUL
        // =========================================================

        private static string DegeriBul(string hamMetin, string veritabaniDegeri, params string[] etiketler)
        {
            if (string.IsNullOrWhiteSpace(hamMetin) || string.IsNullOrWhiteSpace(veritabaniDegeri))
                return string.Empty;

            var satirlar = hamMetin.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(KarsilastirmaMetni).Where(s => s.Length > 0).ToArray();
            var dbDegeri = KarsilastirmaMetni(veritabaniDegeri);
            if (dbDegeri.Length == 0) return string.Empty;

            var etiketVar = false;
            foreach (var etiket in etiketler.Select(KarsilastirmaMetni).OrderByDescending(e => e.Length))
            {
                for (var i = 0; i < satirlar.Length; i++)
                {
                    var baslangic = 0;
                    int index;
                    // Etiket satırın başında ya da ortasında (ikinci sütun) olabilir.
                    while ((index = satirlar[i].IndexOf(etiket, baslangic, StringComparison.Ordinal)) >= 0)
                    {
                        etiketVar = true;
                        var deger = satirlar[i][(index + etiket.Length)..];
                        // Değer bir sonraki satırdaysa (tek sütunlu düzen).
                        if (deger.Length == 0 && i + 1 < satirlar.Length) deger = satirlar[i + 1];
                        // Satırda yanındaki sütunun metni de olabilir, bu yüzden "ile başlıyor" kontrolü.
                        if (deger.StartsWith(dbDegeri, StringComparison.Ordinal)) return veritabaniDegeri;
                        baslangic = index + etiket.Length;
                    }
                }
            }
            // Bazı şablonlarda ad, öğrenci başlığının altında tek satırda bulunur.
            if (!etiketVar && etiketler.Contains("ADSOYAD"))
            {
                var baslik = Array.FindIndex(satirlar, s => s.Contains("OGRENCIBILGILERI", StringComparison.Ordinal));
                if (baslik >= 0 && baslik + 1 < satirlar.Length && satirlar[baslik + 1] == dbDegeri)
                    return veritabaniDegeri;
            }
            return string.Empty;
        }
        private static string AlanArasindanDegerBul(
            string metin,
            string baslangicEtiketi,
            string bitisEtiketi)
        {
            var baslangicIndex =
                metin.IndexOf(
                    baslangicEtiketi,
                    StringComparison.Ordinal);

            if (baslangicIndex < 0)
                return string.Empty;

            var veriBaslangici =
                baslangicIndex +
                baslangicEtiketi.Length;

            var bitisIndex =
                metin.IndexOf(
                    bitisEtiketi,
                    veriBaslangici,
                    StringComparison.Ordinal);

            if (bitisIndex < 0)
                return string.Empty;

            if (bitisIndex <= veriBaslangici)
                return string.Empty;

            return metin
                .Substring(
                    veriBaslangici,
                    bitisIndex - veriBaslangici)
                .Trim(
                    '.',
                    '/',
                    ' ',
                    '\r',
                    '\n',
                    ':',
                    '-');
        }

        // =========================================================
        // ETİKET SONRASI REGEX
        // =========================================================

        private static string EtiketSonrasiRegex(
            string metin,
            string[] etiketler,
            string degerPattern)
        {
            foreach (var etiket in etiketler)
            {
                var index =
                    metin.IndexOf(
                        etiket,
                        StringComparison.Ordinal);

                if (index < 0)
                    continue;

                var baslangic =
                    index + etiket.Length;

                var uzunluk =
                    Math.Min(
                        150,
                        metin.Length - baslangic);

                if (uzunluk <= 0)
                    continue;

                var parca =
                    metin.Substring(
                        baslangic,
                        uzunluk);

                var match =
                    Regex.Match(
                        parca,
                        degerPattern);

                if (match.Success)
                    return match.Value;
            }

            return string.Empty;
        }

        // =========================================================
        // ETİKET SONRASINDA DEĞER BUL
        // =========================================================

        private static string EtiketSonrasiDeger(
            string metin,
            string etiket,
            params string[] sonrakiEtiketler)
        {
            var index =
                metin.IndexOf(
                    etiket,
                    StringComparison.Ordinal);

            if (index < 0)
                return string.Empty;

            var baslangic =
                index + etiket.Length;

            var bitis =
                metin.Length;

            foreach (var sonraki in sonrakiEtiketler)
            {
                if (string.Equals(
                        sonraki,
                        etiket,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                var sonrakiIndex =
                    metin.IndexOf(
                        sonraki,
                        baslangic,
                        StringComparison.Ordinal);

                if (sonrakiIndex >= 0 &&
                    sonrakiIndex < bitis)
                {
                    bitis =
                        sonrakiIndex;
                }
            }

            if (bitis <= baslangic)
                return string.Empty;

            return metin
                .Substring(
                    baslangic,
                    bitis - baslangic)
                .Trim(
                    '.',
                    '/',
                    ' ',
                    '\r',
                    '\n',
                    ':');
        }

        // =========================================================
        // YARDIMCILAR (format ve onay alanı kontrolleri için)
        // =========================================================

        // Telefonu ham metinde "+90 xxx xxx xx xx" biçimi dahil olduğu gibi arar.
        private static string HamTelefonBul(string hamMetin, string bulunanTelefon)
        {
            foreach (Match bicimli in Regex.Matches(hamMetin, @"\+90\s*\d{3}\s*\d{3}\s*\d{2}\s*\d{2}"))
                if (TelefonEslesiyorMu(bicimli.Value, bulunanTelefon))
                    return Regex.Replace(bicimli.Value, @"\s+", " ").Trim();

            return bulunanTelefon;
        }

        // Harfleri boşluklu çıkan PDF alanlarında ("A h m e t") ham adresi okunur hale getirir.
        private static string AdresiHamMetindenBul(string hamMetin, string normalAdres)
        {
            var m = Regex.Match(
                hamMetin,
                @"KAMETG.H\s*ADRES.\s*(?<adres>.*?)SA[ĞG]LIK\s*YARDIM",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);

            if (!m.Success)
                return normalAdres;

            var ham = m.Groups["adres"].Value;
            // "A h m e t   Y e s e v i" gibi harf aralıklarını birleştir
            ham = Regex.Replace(ham, @"(?<=\b\p{L})\s(?=\p{L}\b)", "");
            ham = Regex.Replace(ham, @"\s+", " ").Trim();

            return string.IsNullOrWhiteSpace(ham) ? normalAdres : ham;
        }

        private static bool IsverenMetinAlanlariDoluMu(string hamMetin)
        {
            var satirlar = hamMetin.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(KarsilastirmaMetni).Where(s => s.Length > 0).ToArray();
            var bolum = Array.FindIndex(satirlar, s => s.Contains("ISVERENBILGILERI", StringComparison.Ordinal)
                || s.Contains("ISYERIBILGILERI", StringComparison.Ordinal)
                || s.Contains("STAJYAPILANYERIN", StringComparison.Ordinal)
                || s == "EMPLOYER");
            var adlar = new[] { "ISVERENADSOYAD", "YETKILIADSOYAD", "MUHENDISADSOYAD" };
            var unvanlar = new[] { "ISVERENUNVAN", "YETKILIUNVAN", "MUHENDISUNVANI", "GOREVUNVAN", "GOREVI" };
            if (bolum >= 0)
            {
                adlar = [.. adlar, "ADSOYAD", "ADISOYADI"];
                unvanlar = [.. unvanlar, "UNVAN", "GOREV"];
            }
            bool Dolu(string[] etiketler)
            {
                for (var i = Math.Max(0, bolum + 1); i < satirlar.Length; i++)
                foreach (var etiket in etiketler.OrderByDescending(e => e.Length))
                {
                    if (!satirlar[i].StartsWith(etiket, StringComparison.Ordinal)) continue;
                    var deger = satirlar[i][etiket.Length..];
                    if (deger.Length == 0 && i + 1 < satirlar.Length)
                    {
                        deger = satirlar[i + 1];
                        if (etiketler.Any(e => deger.StartsWith(e, StringComparison.Ordinal)) ||
                            new[] { "IMZA", "KASE", "TELEFON", "EPOSTA", "FIRMA", "GOREV", "UNVAN" }
                                .Any(e => deger.StartsWith(e, StringComparison.Ordinal))) continue;
                    }
                    if (deger.Length >= 2 && deger.Any(char.IsLetter)) return true;
                }
                return false;
            }
            return Dolu(adlar) && Dolu(unvanlar);
        }

        // "ARZ EDERİM" sonrasındaki imza/tarih/ad satırlarında etiketler dışında yazı var mı?
        private static bool OnayAlaniDoluMu(string hamMetin)
        {
            var m = Regex.Match(hamMetin, @"arz\s*ederim", RegexOptions.IgnoreCase);
            if (!m.Success)
                return false;

            var kuyruk = hamMetin.Substring(m.Index + m.Length);

            var kes = Regex.Match(kuyruk, @"T\.?\s*C\.?\s*KOCAEL|4\s*-\s*Herhangi", RegexOptions.IgnoreCase);
            if (kes.Success)
                kuyruk = kuyruk.Substring(0, kes.Index);

            kuyruk = Regex.Replace(kuyruk, @"Tarih|[İI]mza|Ad[ıi]|Soyad[ıi]", "", RegexOptions.IgnoreCase);
            kuyruk = Regex.Replace(kuyruk, @"[\s:\.\-_/]", "");

            return kuyruk.Length > 0;
        }

        // =========================================================
        // E-POSTA BUL
        // =========================================================

        private static string EpostaBul(
            string hamMetin,
            string normalMetin,
            string dbEposta)
        {
            /*
             * PDF'deki gerçek yapı:
             *
             * E-POSTA ADRESİ/TELEFON NO
             * eliflklc.1012@gmail.com/05510785626
             *
             * Bu nedenle artık yalnızca DB'deki e-postayı
             * aramıyoruz. PDF içindeki gerçek e-posta adresini
             * regex ile buluyoruz.
             */

            var eslesmeler =
                Regex.Matches(
                    hamMetin,
                    @"[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}",
                    RegexOptions.IgnoreCase);

            foreach (Match match in eslesmeler)
            {
                if (match.Success)
                    return match.Value.Trim();
            }

            // PDF okuyucu bazı durumlarda boşluk ekleyebilir.
            var temiz =
                Regex.Replace(
                    hamMetin,
                    @"\s+",
                    "");

            var temizEslesme =
                Regex.Match(
                    temiz,
                    @"[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}",
                    RegexOptions.IgnoreCase);

            if (temizEslesme.Success)
                return temizEslesme.Value;

            var normalEslesme =
                Regex.Match(
                    normalMetin,
                    @"[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}");

            if (normalEslesme.Success)
                return normalEslesme.Value.TrimEnd('.', '-').ToLowerInvariant();

            return string.Empty;
        }

        // =========================================================
        // TELEFON BUL
        // =========================================================

        private static string TelefonBul(
            string hamMetin,
            string normalMetin,
            string dbTelefon)
        {
            /*
             * PDF'deki öğrenci telefonu:
             *
             * EPOSTAADRESITELEFONNO
             * eliflklc.1012@gmail.com/05510785626
             *
             * Daha sonra ayrıca:
             *
             * STAJYAPILANYERIN...
             * ...
             * TELEFONNO
             *
             * bulunduğu için etikete körü körüne bakmak yerine
             * telefon formatındaki tüm adayları buluyoruz.
             */

            // "+90 537 055 59 24" biçimi: ham metinden doğrudan oku.
            var bicimli =
                Regex.Match(
                    hamMetin,
                    @"(?<!\d)(?:\+\s*90|0)?[\s\-]*\(?\s*(5\d{2})\s*\)?[\s\-]*(\d{3})[\s\-]*(\d{2})[\s\-]*(\d{2})(?!\d)");

            if (bicimli.Success)
            {
                return bicimli.Groups[1].Value +
                       bicimli.Groups[2].Value +
                       bicimli.Groups[3].Value +
                       bicimli.Groups[4].Value;
            }

            var telefonAdaylari =
                Regex.Matches(
                    normalMetin,
                    @"(?<!\d)0?5\d{9,10}(?!\d)");

            foreach (Match match in telefonAdaylari)
            {
                if (match.Success)
                {
                    var aday =
                        Regex.Replace(
                            match.Value,
                            @"\D",
                            "");

                    return aday;
                }
            }

            return string.Empty;
        }

        // =========================================================
        // STAJ GÜN SAYISI BUL
        // =========================================================

        
        private static string StajGunSayisiBul(
            string metin, string hamMetin)
        {
            // "Daha önce yaptığı staj gün sayısı" alanı yanlışlıkla alınmasın.
            hamMetin = Regex.Replace(hamMetin,
                @"YAPTI[ĞG]I\s*STAJ\s*G[ÜU]N\s*SAY[İIıi]S[İIıi]", "",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            metin = metin.Replace("YAPTIGISTAJGUNSAYISI", "");

            var satir = Regex.Match(hamMetin,
                @"STAJ\s*G[ÜU]N\s*SAY[İIıi]S[İIıi][ \t:.-]*(\d{1,3})(?!\d)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (satir.Success) return satir.Groups[1].Value;

            var etiketler =
                new[]
                {
                    "STAJGUNSAYISI",
                    "STAJGUN",
                    "TOPLAMSTAJGUNSAYISI",
                    "TOPLAMSTAJGUN",
                    "STAJYAPILANGUNSAYISI",
                    "STAJYAPILACAKGUNSAYISI",
                    "STAJSURESI"
                };

            foreach (var etiket in etiketler)
            {
                var index =
                    metin.IndexOf(
                        etiket,
                        StringComparison.Ordinal);

                if (index < 0)
                    continue;

                var baslangic =
                    index + etiket.Length;

                var uzunluk =
                    Math.Min(
                        20,
                        metin.Length - baslangic);

                if (uzunluk <= 0)
                    continue;

                var parca =
                    metin.Substring(
                        baslangic,
                        uzunluk);

                var match =
                    Regex.Match(
                        parca,
                        @"^\d{1,3}");

                if (match.Success)
                    return match.Value;
            }

            return string.Empty;
        }

        // =========================================================
        // GENEL KARŞILAŞTIRMA
        // =========================================================

        private static bool EslesiyorMu(
            string pdfDegeri,
            string veritabaniDegeri)
        {
            if (string.IsNullOrWhiteSpace(
                    pdfDegeri) ||
                string.IsNullOrWhiteSpace(
                    veritabaniDegeri))
            {
                return false;
            }

            return KarsilastirmaMetni(
                       pdfDegeri) ==
                   KarsilastirmaMetni(
                       veritabaniDegeri);
        }

        private static string KarsilastirmaMetni(
            string metin)
        {
            if (string.IsNullOrWhiteSpace(metin))
                return string.Empty;

            var sonuc =
                metin
                    .ToUpperInvariant()
                    .Replace("İ", "I")
                    .Replace("ı", "I")
                    .Replace("Ş", "S")
                    .Replace("Ğ", "G")
                    .Replace("Ü", "U")
                    .Replace("Ö", "O")
                    .Replace("Ç", "C")
                    .Replace("Â", "A");

            return Regex.Replace(
                sonuc,
                @"[^A-Z0-9]",
                "");
        }

        // =========================================================
        // E-POSTA KARŞILAŞTIRMA
        // =========================================================

        private static bool EpostaEslesiyorMu(
            string pdfEposta,
            string dbEposta)
        {
            if (string.IsNullOrWhiteSpace(
                    pdfEposta) ||
                string.IsNullOrWhiteSpace(
                    dbEposta))
            {
                return false;
            }

            var pdf =
                Regex.Replace(
                    pdfEposta,
                    @"\s+",
                    "");

            var db =
                Regex.Replace(
                    dbEposta,
                    @"\s+",
                    "");

            return string.Equals(
                pdf,
                db,
                StringComparison.OrdinalIgnoreCase);
        }

        // =========================================================
        // TELEFON KARŞILAŞTIRMA
        // =========================================================

        private static bool TelefonEslesiyorMu(
            string? pdfTelefon,
            string? dbTelefon)
        {
            var pdf =
                Regex.Replace(
                    pdfTelefon ?? string.Empty,
                    @"\D",
                    "");

            var db =
                Regex.Replace(
                    dbTelefon ?? string.Empty,
                    @"\D",
                    "");

            if (pdf.Length == 0 ||
                db.Length == 0)
            {
                return false;
            }

            // Başındaki 0 ve +90 ülke kodu farklarını tolere ediyoruz.
            static string Sade(string t)
            {
                if (t.Length == 12 && t.StartsWith("90")) t = t[2..];
                return t.TrimStart('0');
            }

            return Sade(pdf) == Sade(db);
        }

        // =========================================================
        // TARİH ÇEVİR
        // =========================================================

        private static bool TarihCevir(
            string tarih,
            out DateTime sonuc)
        {
            return DateTime.TryParseExact(
                tarih,
                new[]
                {
                    "d.M.yyyy",
                    "dd.MM.yyyy",
                    "d/M/yyyy",
                    "dd/MM/yyyy",
                    "d-MM-yyyy",
                    "dd-MM-yyyy"
                },
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out sonuc);
        }

        // =========================================================
        // FORMAT KONTROLÜ
        // =========================================================

        private static bool FormatKontrol(
            string dosyaTuru)
        {
            return IzinliUzantilar.Contains(

                dosyaTuru,
                StringComparer.OrdinalIgnoreCase);
        }
    }
}
