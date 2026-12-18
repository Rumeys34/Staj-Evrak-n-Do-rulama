using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StajEvrakDogrulama.Data;
using StajEvrakDogrulama.Models;
using StajEvrakDogrulama.Yardimcilar;

namespace StajEvrakDogrulama.Controllers
{
    public class GirisController : Controller
    {
        private const int MaksimumHataliDeneme = 5;
        private const int KilitSuresiDakika = 15;

        private readonly VeritabaniBaglami _veritabani;

        public GirisController(VeritabaniBaglami veritabani)
        {
            _veritabani = veritabani;
        }

        // Giriş sayfasını açar
        [HttpGet]
        public IActionResult Index()
        {
            return View(new Login());
        }

        // Kullanıcı giriş işlemi
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(Login model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";

            var kullanici = await _veritabani.Kullanicilar
                .FirstOrDefaultAsync(k =>
                    k.KullaniciAdi == model.KullaniciAdi ||
                    k.Eposta == model.KullaniciAdi);

            // Hesap kilitli mi?
            if (kullanici != null &&
                kullanici.KilitBitis.HasValue &&
                kullanici.KilitBitis.Value > DateTime.Now)
            {
                var kalan = (int)Math.Ceiling(
                    (kullanici.KilitBitis.Value - DateTime.Now).TotalMinutes);

                await LogYaz(model.KullaniciAdi, false, "Kilitli hesaba giriş denemesi", ip);

                ModelState.AddModelError(
                    "",
                    $"Çok fazla hatalı deneme nedeniyle hesap kilitlendi. " +
                    $"{kalan} dakika sonra tekrar deneyin.");

                return View(model);
            }

            if (kullanici == null ||
                !SifreYardimcisi.SifreDogruMu(
                    model.Sifre,
                    kullanici.SifreHash))
            {
                if (kullanici != null)
                {
                    // Kilit süresi dolduysa sayaç sıfırdan başlar.
                    if (kullanici.KilitBitis.HasValue)
                    {
                        kullanici.KilitBitis = null;
                        kullanici.BasarisizGirisSayisi = 0;
                    }

                    kullanici.BasarisizGirisSayisi++;

                    if (kullanici.BasarisizGirisSayisi >= MaksimumHataliDeneme)
                    {
                        kullanici.KilitBitis =
                            DateTime.Now.AddMinutes(KilitSuresiDakika);
                    }

                    await _veritabani.SaveChangesAsync();
                }

                await LogYaz(
                    model.KullaniciAdi,
                    false,
                    kullanici == null
                        ? "Kullanıcı bulunamadı"
                        : $"Hatalı şifre ({kullanici.BasarisizGirisSayisi}/{MaksimumHataliDeneme})",
                    ip);

                ModelState.AddModelError(
                    "",
                    kullanici != null &&
                    kullanici.KilitBitis.HasValue
                        ? $"5 hatalı deneme yapıldı. Hesap {KilitSuresiDakika} dakika kilitlendi."
                        : "Kullanıcı adı veya şifre hatalı.");

                return View(model);
            }

            // Başarılı giriş: sayaç sıfırlanır.
            kullanici.BasarisizGirisSayisi = 0;
            kullanici.KilitBitis = null;
            await _veritabani.SaveChangesAsync();
            await LogYaz(model.KullaniciAdi, true, "Başarılı giriş", ip);

            if (kullanici.Rol != "ROLE_STUDENT" &&
                kullanici.Rol != "ROLE_ADMIN")
            {
                ModelState.AddModelError(
                    "",
                    "Kullanıcı rolü tanınmıyor.");

                return View(model);
            }

            var bilgiler = new List<Claim>
            {
                new Claim(
                    ClaimTypes.NameIdentifier,
                    kullanici.Id.ToString()),

                new Claim(
                    ClaimTypes.Name,
                    kullanici.AdSoyad),

                new Claim(
                    ClaimTypes.Role,
                    kullanici.Rol)
            };

            var kimlik = new ClaimsIdentity(
                bilgiler,
                CookieAuthenticationDefaults.AuthenticationScheme);

            var kullaniciBilgisi = new ClaimsPrincipal(kimlik);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                kullaniciBilgisi);

            // Öğrenci ise öğrenci paneline gönder
            if (kullanici.Rol == "ROLE_STUDENT")
            {
                return RedirectToAction("Index", "Ogrenci");
            }

            // Admin ise yönetici paneline gönder
            return RedirectToAction("Index", "Yonetici");
        }

        private async Task LogYaz(
            string kullaniciAdi, bool basarili, string aciklama, string ip)
        {
            _veritabani.GirisLoglari.Add(new GirisLogu
            {
                KullaniciAdi = kullaniciAdi ?? "",
                Basarili = basarili,
                Aciklama = aciklama,
                IpAdresi = ip,
                Tarih = DateTime.Now
            });

            await _veritabani.SaveChangesAsync();
        }

        // Yetkisiz erişim: 403 döner ve giriş sayfasını gösterir (Doküman 4.2)
        [HttpGet]
        public IActionResult Yetkisiz()
        {
            Response.StatusCode = 403;

            ModelState.AddModelError(
                "",
                "Bu sayfaya erişim yetkiniz yok. Lütfen uygun bir hesapla giriş yapın.");

            return View("Index", new Login());
        }

        // Çıkış işlemi
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cikis()
        {
            await HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme);

            return RedirectToAction("Index", "Giris");
        }
    }
}
