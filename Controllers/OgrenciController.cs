using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StajEvrakDogrulama.Data;
using StajEvrakDogrulama.Models;
using StajEvrakDogrulama.Services;

namespace StajEvrakDogrulama.Controllers
{
    [Authorize(Roles = "ROLE_STUDENT")]
    public class OgrenciController : Controller
    {
        private readonly VeritabaniBaglami _db;
        private readonly Ek16KontrolService _kontrolService;
        private readonly IWebHostEnvironment _environment;
        private readonly GoogleFormService _googleForm;
        private readonly BelgeTamamlamaService _tamamlama;


        private static readonly string[] IzinliUzantilar =
        {
            ".pdf",
            ".doc",
            ".docx",
            ".jpg",
            ".jpeg",
            ".png"
        };

        public OgrenciController(
            VeritabaniBaglami db,
            Ek16KontrolService kontrolService,
            IWebHostEnvironment environment,
            GoogleFormService googleForm,
            BelgeTamamlamaService tamamlama)
        {
            _db = db;
            _kontrolService = kontrolService;
            _environment = environment;
            _googleForm = googleForm;
            _tamamlama = tamamlama;
        }
        

        // --------------------------------------------------
        // ÖĞRENCİ ID BİLGİSİNİ ALMA
        // --------------------------------------------------

        private bool OgrenciIdAl(out int userId)
        {
            var idText =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            return int.TryParse(idText, out userId);
        }

        // --------------------------------------------------
        // ÖĞRENCİ ANA SAYFASI
        // --------------------------------------------------

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            if (!OgrenciIdAl(out var userId))
                return Forbid();

            var student = await _db.Ogrenciler
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == userId);

            if (student == null)
                return NotFound();

            return View(student);
        }

        // --------------------------------------------------
        // ÖĞRENCİNİN SON BELGESİNİ GETİRME
        // --------------------------------------------------

        private async Task<Ek16Belge?> SonBelgeyiGetirAsync(int userId)
        {
            return await _db.Ek16Belgeler
                .AsNoTracking()
                .Where(x => x.OgrenciId == userId)
                .OrderByDescending(x => x.YuklenmeTarihi)
                .FirstOrDefaultAsync();
        }

        // --------------------------------------------------
        // EK-16 YÜKLEME SAYFASINI AÇMA
        // --------------------------------------------------

        [HttpGet]
        public async Task<IActionResult> Ek16Yukle()
        {
            if (!OgrenciIdAl(out var userId))
                return Forbid();

            var sonBelge =
                await SonBelgeyiGetirAsync(userId);

            return View(sonBelge);
        }

        // --------------------------------------------------
        // EK-16 DOSYASI YÜKLEME
        // --------------------------------------------------

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Ek16Yukle(IFormFile dosya, int[]? gunler)
        {
            if (!OgrenciIdAl(out var userId))
                return Forbid();

            // Dosya seçilip seçilmediğini kontrol et
            if (dosya == null || dosya.Length == 0)
            {
                ViewBag.Hata =
                    "Lütfen yüklemek istediğiniz Ek-16 dosyasını seçin.";

                return View(
                    await SonBelgeyiGetirAsync(userId));
            }
            // Tamamlanmış belge bir daha değiştirilemez.
            var tamamlanmisVar = await _db.Ek16Belgeler
                .AnyAsync(x =>
                    x.OgrenciId == userId &&
                    x.Durum == Ek16Belge.DurumTamamlandi);

            if (tamamlanmisVar)
            {
                ViewBag.Hata =
                    "Belgeniz tamamlandı; artık yeni belge yüklenemez veya " +
                    "değiştirilemez. Değişiklik için yönetici ile iletişime geçin.";

                return View(await SonBelgeyiGetirAsync(userId));
            }

            // Haftalık staj günleri (0=Pazar ... 6=Cumartesi)
            var secilenGunler = (gunler ?? Array.Empty<int>())
                .Where(g => g >= 0 && g <= 6)
                .Distinct()
                .OrderBy(g => g == 0 ? 7 : g)
                .ToList();

            if (secilenGunler.Count == 0)
            {
                ViewBag.Hata =
                    "Lütfen haftalık staj günlerinizi en az bir gün olacak şekilde seçin.";

                return View(await SonBelgeyiGetirAsync(userId));
            }

            // Dosya uzantısını al
            var uzanti = Path.GetExtension(dosya.FileName)
                .ToLowerInvariant();

            // İzin verilen formatları kontrol et
            if (!IzinliUzantilar.Contains(
                    uzanti,
                    StringComparer.OrdinalIgnoreCase))
            {
                ViewBag.Hata =
                    "Geçersiz dosya formatı. " +
                    "PDF, DOC, DOCX, JPG, JPEG veya PNG dosyası yükleyebilirsiniz.";

                return View(
                    await SonBelgeyiGetirAsync(userId));
            }

            // wwwroot/uploads/ek16 klasörünü oluştur
            var webRootPath = _environment.WebRootPath;

            if (string.IsNullOrWhiteSpace(webRootPath))
            {
                webRootPath = Path.Combine(
                    _environment.ContentRootPath,
                    "wwwroot");
            }

            var uploadsFolder = Path.Combine(
                webRootPath,
                "uploads",
                "ek16");

            Directory.CreateDirectory(uploadsFolder);

            // Dosyaya benzersiz bir isim ver
            var yeniDosyaAdi =
                $"{Guid.NewGuid():N}{uzanti}";

            var fizikselDosyaYolu = Path.Combine(
                uploadsFolder,
                yeniDosyaAdi);

            // Dosyayı sunucuya kaydet
            try
            {
                await using var stream = new FileStream(
                    fizikselDosyaYolu,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None);

                await dosya.CopyToAsync(stream);
            }
            catch (IOException)
            {
                ViewBag.Hata =
                    "Dosya sunucuya kaydedilemedi. Lütfen tekrar deneyin.";

                return View(
                    await SonBelgeyiGetirAsync(userId));
            }
            catch (UnauthorizedAccessException)
            {
                ViewBag.Hata =
                    "Dosya kayıt klasörüne erişilemiyor.";

                return View(
                    await SonBelgeyiGetirAsync(userId));
            }

            // Veritabanına kaydedilecek belge nesnesi
            var belge = new Ek16Belge
            {
                OgrenciId = userId,

                DosyaAdi = Path.GetFileName(dosya.FileName),

                DosyaYolu = $"/uploads/ek16/{yeniDosyaAdi}",

                DosyaTuru = uzanti,

                YuklenmeTarihi = DateTime.Now,
                StajHaftaGunleri = string.Join(",", secilenGunler),

                // Önceki belgeden Google Form bağlantısını koru.
                GoogleFormUrl = await _db.Ek16Belgeler
                    .Where(x => x.OgrenciId == userId)
                    .OrderByDescending(x => x.YuklenmeTarihi)
                    .Select(x => x.GoogleFormUrl)
                    .FirstOrDefaultAsync() ?? string.Empty,

                Durum = Ek16Belge.DurumKontrolBekliyor,

                KontrolRaporu = string.Empty
            };

            // Belgeyi veritabanına ekle
            _db.Ek16Belgeler.Add(belge);

            await _db.SaveChangesAsync();

            // Kaydedilen belgeyi kontrol servisine gönder
            await _kontrolService.KontrolEt(belge.Id);

            TempData["Mesaj"] =
                "Ek-16 dosyanız başarıyla yüklendi ve kontrol işlemine gönderildi.";

            return RedirectToAction(nameof(Ek16Yukle));
        }
        // --------------------------------------------------
        // GOOGLE FORM URL'Sİ KAYDETME
        // --------------------------------------------------

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GoogleFormKaydet(
            string? googleFormUrl,
            CancellationToken ct)
        {
            if (!OgrenciIdAl(out var userId))
                return Forbid();

            var belge = await _db.Ek16Belgeler
                .Where(x => x.OgrenciId == userId)
                .OrderByDescending(x => x.YuklenmeTarihi)
                .FirstOrDefaultAsync(ct);

            if (belge == null)
            {
                TempData["Popup"] = "Önce Ek-16 belgenizi yüklemelisiniz.";
                return RedirectToAction(nameof(Ek16Yukle));
            }

            if (belge.Durum == Ek16Belge.DurumTamamlandi)
            {
                TempData["Popup"] =
                    "Belgeniz tamamlandı; Google Form bağlantısı değiştirilemez.";
                return RedirectToAction(nameof(Ek16Yukle));
            }

            var bilgi = await _googleForm.DogrulaAsync(googleFormUrl, ct);

            if (!bilgi.Gecerli)
            {
                // Ekranda pop-up olarak gösterilir.
                TempData["Popup"] = "Google Form bağlantısı geçersiz: " + bilgi.Mesaj;
                return RedirectToAction(nameof(Ek16Yukle));
            }

            belge.GoogleFormUrl = googleFormUrl!.Trim();
            belge.GoogleFormSonuc = string.Empty;

            await _db.SaveChangesAsync(ct);

            // Belge zaten onaylıysa form şimdi doldurulur ve belge tamamlanır.
            var sonuc = await _tamamlama.TamamlamayiDeneAsync(belge.Id, ct);

            TempData["Mesaj"] = sonuc.Tamamlandi
                ? sonuc.Mesaj
                : "Google Form bağlantısı kaydedildi. " +
                "Belgeniz onaylandığında form otomatik doldurulacak.";

            return RedirectToAction(nameof(Ek16Yukle));
        }

        // --------------------------------------------------
        // MÜHENDİSİN MEZUN OLDUĞU BÖLÜM (mühendis sayısı < 5)
        // --------------------------------------------------

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MuhendisBolumuKaydet(
            string? muhendisBolumu,
            CancellationToken ct)
        {
            if (!OgrenciIdAl(out var userId))
                return Forbid();

            var belge = await _db.Ek16Belgeler
                .Where(x => x.OgrenciId == userId)
                .OrderByDescending(x => x.YuklenmeTarihi)
                .FirstOrDefaultAsync(ct);

            if (belge == null || belge.Durum == Ek16Belge.DurumTamamlandi)
                return RedirectToAction(nameof(Ek16Yukle));

            if (string.IsNullOrWhiteSpace(muhendisBolumu) ||
                muhendisBolumu.Trim().Length > 120)
            {
                TempData["Popup"] =
                    "Lütfen mühendisin mezun olduğu bölümü yazın (en fazla 120 karakter).";

                return RedirectToAction(nameof(Ek16Yukle));
            }

            belge.MuhendisBolumu = muhendisBolumu.Trim();

            await _db.SaveChangesAsync(ct);

            TempData["Mesaj"] = "Mühendis bölüm bilgisi kaydedildi.";

            return RedirectToAction(nameof(Ek16Yukle));
        }

        // --------------------------------------------------
        // PDF HAM METİN TESTİ
        // --------------------------------------------------

        [HttpGet]
        public async Task<IActionResult> PdfMetinTest()
        {
            if (!OgrenciIdAl(out var userId))
                return Forbid();

            var belge = await _db.Ek16Belgeler
                .Where(x => x.OgrenciId == userId)
                .OrderByDescending(x => x.YuklenmeTarihi)
                .FirstOrDefaultAsync();

            if (belge == null)
                return Content("Ek-16 belgesi bulunamadı.");

            var webRootPath = _environment.WebRootPath;

            if (string.IsNullOrWhiteSpace(webRootPath))
            {
                webRootPath = Path.Combine(
                    _environment.ContentRootPath,
                    "wwwroot");
            }

            var fizikselDosyaYolu = Path.Combine(
                webRootPath,
                belge.DosyaYolu
                    .TrimStart('/')
                    .Replace(
                        '/',
                        Path.DirectorySeparatorChar));

            if (!System.IO.File.Exists(fizikselDosyaYolu))
            {
                return Content(
                    $"PDF bulunamadı:\n{fizikselDosyaYolu}");
            }

            if (!belge.DosyaTuru.Equals(
                    ".pdf",
                    StringComparison.OrdinalIgnoreCase))
            {
                return Content(
                    "Ham metin testi yalnızca PDF dosyaları için yapılabilir.");
            }

            using var document =
                UglyToad.PdfPig.PdfDocument.Open(
                    fizikselDosyaYolu);

            var sb =
                new System.Text.StringBuilder();

            foreach (var sayfa in document.GetPages())
            {
                sb.AppendLine("========== SAYFA ==========");
                sb.AppendLine(sayfa.Text);
                sb.AppendLine();
            }

            return Content(sb.ToString());
        }
    }
}