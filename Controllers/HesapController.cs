using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StajEvrakDogrulama.Data;
using StajEvrakDogrulama.Yardimcilar;

namespace StajEvrakDogrulama.Controllers;

public sealed class SifreDegistirmeModeli
{
    [Required, DataType(DataType.Password)]
    public string MevcutSifre { get; set; } = "";

    [Required, MinLength(12), DataType(DataType.Password)]
    public string YeniSifre { get; set; } = "";

    [Required, Compare(nameof(YeniSifre)), DataType(DataType.Password)]
    public string YeniSifreTekrar { get; set; } = "";
}

[Authorize]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class HesapController(VeritabaniBaglami db) : Controller
{
    [HttpGet]
    public IActionResult SifreDegistir() => View(new SifreDegistirmeModeli());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SifreDegistir(SifreDegistirmeModeli model)
    {
        if (!ModelState.IsValid) return View(model);
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            return Forbid();
        var user = await db.Kullanicilar.FindAsync(id);
        if (user == null) return NotFound();
        if (!SifreYardimcisi.SifreDogruMu(model.MevcutSifre, user.SifreHash))
        {
            ModelState.AddModelError("", "Mevcut şifre hatalı.");
            return View(model);
        }
        user.SifreHash = SifreYardimcisi.SifreyiHashle(model.YeniSifre);
        await db.SaveChangesAsync();
        await HttpContext.SignOutAsync();
        TempData["Mesaj"] = "Şifreniz değiştirildi. Yeniden giriş yapın.";
        return RedirectToAction("Index", "Giris");
    }
}
