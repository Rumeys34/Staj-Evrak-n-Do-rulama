using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StajEvrakDogrulama.Data;
using StajEvrakDogrulama.Models;
using StajEvrakDogrulama.Services;

namespace StajEvrakDogrulama.Controllers
{
    [Authorize(Roles = "ROLE_ADMIN")]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public class YoneticiController : Controller
    {
        private readonly VeritabaniBaglami _db;
        private readonly StudentImportService _studentImportService;
        private readonly BelgeTamamlamaService _tamamlama;
        private readonly Ek17Service _ek17;
        private readonly IWebHostEnvironment _env;

        public YoneticiController(
            VeritabaniBaglami db,
            StudentImportService studentImportService,
            BelgeTamamlamaService tamamlama,
            Ek17Service ek17,
            IWebHostEnvironment env)
        {
            _db = db;
            _studentImportService = studentImportService;
            _tamamlama = tamamlama;
            _ek17 = ek17;
            _env = env;
        }

        // --------------------------------------------------
        // ANA PANEL (listeleme + filtreleme)
        // --------------------------------------------------

        public async Task<IActionResult> Index(AdminFiltre filtre)
        {
            var model = await DashboardModeliniGetirAsync(filtre);
            return View(model);
        }

        // --------------------------------------------------
        // ÖĞRENCİ VERİ SETİ İÇE AKTARMA
        // --------------------------------------------------

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Import(
            IFormFile? file,
            CancellationToken cancellationToken)
        {
            if (file is null)
            {
                ViewBag.UploadError = "Lütfen bir CSV veya XLSX dosyası seçin.";
                return View(nameof(Index), await DashboardModeliniGetirAsync(new AdminFiltre(), cancellationToken));
            }

            ViewBag.ImportResult = await _studentImportService.ImportAsync(
                file,
                cancellationToken);

            var model = await DashboardModeliniGetirAsync(new AdminFiltre(), cancellationToken);
            return View(nameof(Index), model);
        }

        [HttpGet]
        public IActionResult CsvTemplate()
        {
            const string csv =
                "AdSoyad,KullaniciAdi,Eposta,TcKimlikNo,OgrenciNo,Bolum,TelefonNo,IkametgahAdresi,DogumTarihi,TeslimYili,OncekiStajGunSayisi,Uyruk,SaglikYardimiDurumu\r\n";

            var bytes = System.Text.Encoding.UTF8.GetPreamble()
                .Concat(System.Text.Encoding.UTF8.GetBytes(csv))
                .ToArray();

            return File(bytes, "text/csv; charset=utf-8", "ogrenci-sablonu.csv");
        }

        // --------------------------------------------------
        // BELGE DETAYI (evrak + OCR sonuçları + rapor)
        // --------------------------------------------------

        [HttpGet]
        public async Task<IActionResult> Belge(int id)
        {
            var belge = await _db.Ek16Belgeler
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id);

            if (belge == null)
                return NotFound();

            var ogrenci = await _db.Ogrenciler
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == belge.OgrenciId);

            return View(new BelgeSatiri
            {
                Belge = belge,
                AdSoyad = ogrenci?.AdSoyad ?? "(öğrenci silinmiş)",
                OgrenciNo = ogrenci?.OgrenciNo ?? "-",
                Bolum = ogrenci?.Bolum ?? "-"
            });
        }

        // Yüklenen dosyayı yalnızca admin görüntüleyebilir.
        [HttpGet]
        public async Task<IActionResult> Dosya(int id)
        {
            var belge = await _db.Ek16Belgeler
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id);

            if (belge == null)
                return NotFound();

            var yol = FizikselYol(belge);
            await BelgeDosyaDeposu.DiskeYazAsync(_env, _db, belge);

            if (!System.IO.File.Exists(yol))
                return NotFound("Dosya sunucuda bulunamadı.");

            var tur = belge.DosyaTuru.ToLowerInvariant() switch
            {
                ".pdf" => "application/pdf",
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".doc" => "application/msword",
                _ => "application/octet-stream"
            };

            return PhysicalFile(yol, tur, belge.DosyaAdi);
        }

        // --------------------------------------------------
        // DURUM İŞLEMLERİ
        // --------------------------------------------------

        // İmza/kaşe görsel kontrolü yapıldıktan sonra yönetici onaylar.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Onayla(int id, CancellationToken ct)
        {
            var belge = await _db.Ek16Belgeler.FirstOrDefaultAsync(x => x.Id == id, ct);

            if (belge == null)
                return NotFound();

            if (belge.Durum != Ek16Belge.DurumInceleniyor ||
                !belge.FormatKontrolu || !belge.OgrenciBilgileriKontrolu ||
                !belge.TcKimlikKontrolu || !belge.IletisimBilgileriKontrolu ||
                !belge.TarihKontrolu || !belge.StajGunKontrolu || !belge.BosAlanKontrolu)
            {
                TempData["Mesaj"] =
                    "Yalnızca otomatik kontrolleri geçmiş (İnceleniyor) belgeler onaylanabilir.";

                return RedirectToAction(nameof(Belge), new { id });
            }

            if (belge.MuhendisSayisi is < 5 && string.IsNullOrWhiteSpace(belge.MuhendisBolumu))
            {
                TempData["Mesaj"] = "Mühendis sayısı 5'in altındaysa mezun olunan bölüm girilmelidir.";
                return RedirectToAction(nameof(Belge), new { id });
            }

            belge.Durum = Ek16Belge.DurumOnaylandi;
            belge.ImzaKontrolu = true;
            belge.KaseKontrolu = true;

            belge.KontrolRaporu +=
                Environment.NewLine +
                $"[{DateTime.Now:dd.MM.yyyy HH:mm}] Yönetici imza ve kaşe alanlarını görsel olarak kontrol edip belgeyi onayladı.";

            await _db.SaveChangesAsync(ct);

            // Google Form URL'si varsa belge hemen Tamamlandı olur.
            var sonuc = await _tamamlama.TamamlamayiDeneAsync(belge.Id, ct);

            TempData["Mesaj"] = sonuc.Tamamlandi
                ? "Belge onaylandı ve tamamlandı. " + sonuc.Mesaj
                : "Belge onaylandı. Tamamlanma bekliyor: " + sonuc.Mesaj;

            return RedirectToAction(nameof(Belge), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> HataliIsaretle(
            int id,
            string? not,
            CancellationToken ct)
        {
            var belge = await _db.Ek16Belgeler.FirstOrDefaultAsync(x => x.Id == id, ct);

            if (belge == null)
                return NotFound();

            if (belge.Tamamlandi)
            {
                TempData["Mesaj"] = "Tamamlanan belgenin durumu değiştirilemez.";
                return RedirectToAction(nameof(Belge), new { id });
            }

            belge.Durum = Ek16Belge.DurumHataliEksik;

            var aciklama = string.IsNullOrWhiteSpace(not)
                ? "Yönetici belgeyi hatalı/eksik olarak işaretledi."
                : "Yönetici notu: " + not.Trim();

            belge.KontrolRaporu +=
                Environment.NewLine +
                $"[{DateTime.Now:dd.MM.yyyy HH:mm}] {aciklama}";

            await _db.SaveChangesAsync(ct);

            TempData["Mesaj"] = "Belge Hatalı/Eksik olarak işaretlendi.";

            return RedirectToAction(nameof(Belge), new { id });
        }

        // Onaylı ama tamamlanamayan belge için (ör. form sonradan düzeldi)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TamamlamayiTekrarDene(int id, CancellationToken ct)
        {
            var sonuc = await _tamamlama.TamamlamayiDeneAsync(id, ct);

            TempData["Mesaj"] = sonuc.Mesaj;

            return RedirectToAction(nameof(Belge), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Sil(int id, CancellationToken ct)
        {
            var belge = await _db.Ek16Belgeler.FirstOrDefaultAsync(x => x.Id == id, ct);

            if (belge == null)
                return NotFound();

            var yol = FizikselYol(belge);

            _db.Ek16Belgeler.Remove(belge);
            await _db.SaveChangesAsync(ct);

            try
            {
                if (System.IO.File.Exists(yol))
                    System.IO.File.Delete(yol);
            }
            catch (IOException)
            {
                // Kayıt silindi; dosya silinemediyse sessizce devam et.
            }

            TempData["Mesaj"] = "Belge silindi.";

            return RedirectToAction(nameof(Index));
        }

        // --------------------------------------------------
        // EK-17 ÜRETİMİ
        // --------------------------------------------------

        [HttpGet]
        public async Task<IActionResult> Ek17Uret(int id)
        {
            var belge = await _db.Ek16Belgeler
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id);

            if (belge == null)
                return NotFound();

            if (!belge.Tamamlandi)
            {
                TempData["Mesaj"] = "Ek-17 yalnızca tamamlanan başvurulardan üretilebilir.";
                return RedirectToAction(nameof(Belge), new { id });
            }

            var ogrenci = await _db.Ogrenciler
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == belge.OgrenciId);

            if (ogrenci == null)
                return NotFound("Öğrenci kaydı bulunamadı.");

            byte[] bytes;
            try
            {
                bytes = _ek17.Uret(ogrenci, belge, User.Identity?.Name ?? "");
            }
            catch (FileNotFoundException ex)
            {
                TempData["Mesaj"] = ex.Message;
                return RedirectToAction(nameof(Belge), new { id });
            }

            var dosyaAdi = $"Ek17_{ogrenci.OgrenciNo}.xlsx";

            return File(
                bytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                dosyaAdi);
        }

        // --------------------------------------------------
        // TÜM TAMAMLANAN BAŞVURULAR İÇİN TEK Ek-17 LİSTESİ
        // --------------------------------------------------

        [HttpGet]
        public async Task<IActionResult> Ek17Toplu()
        {
            var belgeler = await _db.Ek16Belgeler
                .AsNoTracking()
                .Where(x => x.Durum == Ek16Belge.DurumTamamlandi)
                .OrderBy(x => x.OgrenciId)
                .ToListAsync();

            if (belgeler.Count == 0)
            {
                TempData["Mesaj"] = "Tamamlanan başvuru olmadığı için Ek-17 üretilemedi.";
                return RedirectToAction(nameof(Index), new { sekme = "tamamlanan" });
            }

            var idler = belgeler.Select(x => x.OgrenciId).ToList();
            var ogrenciler = await _db.Ogrenciler
                .AsNoTracking()
                .Where(x => idler.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id);

            var kayitlar = belgeler
                .Where(b => ogrenciler.ContainsKey(b.OgrenciId))
                .Select(b => (ogrenciler[b.OgrenciId], b))
                .ToList();

            try
            {
                var bytes = _ek17.TopluUret(kayitlar, User.Identity?.Name ?? "");

                return File(
                    bytes,
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    $"Ek17_Liste_{DateTime.Now:yyyyMMdd}.xlsx");
            }
            catch (FileNotFoundException ex)
            {
                TempData["Mesaj"] = ex.Message;
                return RedirectToAction(nameof(Index), new { sekme = "tamamlanan" });
            }
        }

        // --------------------------------------------------
        // RAPOR (CSV) — filtrelenmiş belge listesi
        // --------------------------------------------------

        [HttpGet]
        public async Task<IActionResult> RaporCsv(AdminFiltre filtre)
        {
            var model = await DashboardModeliniGetirAsync(filtre);

            var satirlar = model.Belgeler.Concat(model.Tamamlananlar)
                .OrderByDescending(x => x.Belge.YuklenmeTarihi);

            var sb = new StringBuilder();

            sb.AppendLine(
                "BelgeId;AdSoyad;OgrenciNo;Bolum;Dosya;YuklenmeTarihi;Durum;" +
                "StajBaslangic;StajBitis;StajGunSayisi;GoogleFormGonderildi");

            static string Temiz(string? s) =>
                "\"" + (s ?? string.Empty).Replace("\"", "\"\"") + "\"";

            static string Tarih(DateTime? t) =>
                t?.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) ?? "";

            foreach (var s in satirlar)
            {
                sb.AppendLine(string.Join(";",
                    s.Belge.Id,
                    Temiz(s.AdSoyad),
                    Temiz(s.OgrenciNo),
                    Temiz(s.Bolum),
                    Temiz(s.Belge.DosyaAdi),
                    s.Belge.YuklenmeTarihi.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture),
                    Temiz(s.Belge.Durum),
                    Tarih(s.Belge.StajBaslangic),
                    Tarih(s.Belge.StajBitis),
                    s.Belge.StajGunSayisi?.ToString() ?? "",
                    s.Belge.GoogleFormGonderildi ? "Evet" : "Hayır"));
            }

            var bytes = Encoding.UTF8.GetPreamble()
                .Concat(Encoding.UTF8.GetBytes(sb.ToString()))
                .ToArray();

            return File(bytes, "text/csv; charset=utf-8", "belge-raporu.csv");
        }

        // --------------------------------------------------
        // YARDIMCILAR
        // --------------------------------------------------

        private string FizikselYol(Ek16Belge belge)
        {
            return BelgeDosyaDeposu.Yol(_env, belge.DosyaYolu);
        }

        private static bool Eslesiyor(BelgeSatiri s, AdminFiltre f)
        {
            if (!string.IsNullOrWhiteSpace(f.Durum) &&
                !string.Equals(s.Belge.Durum, f.Durum, StringComparison.Ordinal))
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(f.Bolum) &&
                !string.Equals(s.Bolum, f.Bolum, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (f.Baslangic.HasValue &&
                s.Belge.YuklenmeTarihi.Date < f.Baslangic.Value.Date)
            {
                return false;
            }

            if (f.Bitis.HasValue &&
                s.Belge.YuklenmeTarihi.Date > f.Bitis.Value.Date)
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(f.Arama))
            {
                var ara = f.Arama.Trim();
                var tr = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;

                bool Icerir(string? kaynak) =>
                    kaynak != null &&
                    tr.IndexOf(kaynak, ara, CompareOptions.IgnoreCase) >= 0;

                if (!Icerir(s.AdSoyad) &&
                    !Icerir(s.OgrenciNo) &&
                    !Icerir(s.Belge.DosyaAdi))
                {
                    return false;
                }
            }

            return true;
        }

        private async Task<AdminDashboardViewModel> DashboardModeliniGetirAsync(
            AdminFiltre filtre,
            CancellationToken cancellationToken = default)
        {
            var tumOgrenciler = await _db.Ogrenciler
                .AsNoTracking()
                .OrderBy(student => student.AdSoyad)
                .ToListAsync(cancellationToken);

            var tumBelgeler = await _db.Ek16Belgeler
                .AsNoTracking()
                .OrderByDescending(belge => belge.YuklenmeTarihi)
                .ToListAsync(cancellationToken);

            var ogrenciSozlugu = tumOgrenciler.ToDictionary(o => o.Id);

            var satirlar = tumBelgeler
                .Select(b =>
                {
                    ogrenciSozlugu.TryGetValue(b.OgrenciId, out var o);

                    return new BelgeSatiri
                    {
                        Belge = b,
                        AdSoyad = o?.AdSoyad ?? "(öğrenci silinmiş)",
                        OgrenciNo = o?.OgrenciNo ?? "-",
                        Bolum = o?.Bolum ?? "-"
                    };
                })
                .ToList();

            var filtreli = satirlar.Where(s => Eslesiyor(s, filtre)).ToList();

            // Öğrenci listesi de aynı arama/bölüm filtresiyle daraltılır.
            var ogrenciler = tumOgrenciler
                .Where(o =>
                    (string.IsNullOrWhiteSpace(filtre.Bolum) ||
                     string.Equals(o.Bolum, filtre.Bolum, StringComparison.OrdinalIgnoreCase)) &&
                    (string.IsNullOrWhiteSpace(filtre.Arama) ||
                     CultureInfo.GetCultureInfo("tr-TR").CompareInfo.IndexOf(
                         o.AdSoyad, filtre.Arama.Trim(), CompareOptions.IgnoreCase) >= 0 ||
                     o.OgrenciNo.Contains(filtre.Arama.Trim(), StringComparison.OrdinalIgnoreCase)))
                .ToList();

            return new AdminDashboardViewModel
            {
                Students = ogrenciler,
                Belgeler = filtreli.Where(s => !s.Belge.Tamamlandi).ToList(),
                Tamamlananlar = filtreli.Where(s => s.Belge.Tamamlandi).ToList(),
                Filtre = filtre,
                ToplamBelge = tumBelgeler.Count,
                DurumSayilari = tumBelgeler
                    .GroupBy(b => b.Durum)
                    .ToDictionary(g => g.Key, g => g.Count()),
                Bolumler = tumOgrenciler
                    .Select(o => o.Bolum)
                    .Where(b => !string.IsNullOrWhiteSpace(b))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(b => b)
                    .ToList()
            };
        }
    }
}
