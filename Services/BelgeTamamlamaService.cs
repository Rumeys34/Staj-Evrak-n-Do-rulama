using Microsoft.EntityFrameworkCore;
using StajEvrakDogrulama.Data;
using StajEvrakDogrulama.Models;

namespace StajEvrakDogrulama.Services
{
    public sealed record TamamlamaSonucu(bool Tamamlandi, string Mesaj);

    public sealed class BelgeTamamlamaService
    {
        private readonly VeritabaniBaglami _db;
        private readonly GoogleFormService _googleForm;

        public BelgeTamamlamaService(VeritabaniBaglami db, GoogleFormService googleForm)
        {
            _db = db;
            _googleForm = googleForm;
        }

        public async Task<TamamlamaSonucu> TamamlamayiDeneAsync(
            int belgeId, CancellationToken ct = default)
        {
            var belge = await _db.Ek16Belgeler.FirstOrDefaultAsync(x => x.Id == belgeId, ct);

            if (belge == null)
                return new TamamlamaSonucu(false, "Belge bulunamadı.");

            if (belge.Durum == Ek16Belge.DurumTamamlandi)
                return new TamamlamaSonucu(true, "Belge zaten tamamlandı.");

            if (belge.Durum != Ek16Belge.DurumOnaylandi)
                return new TamamlamaSonucu(false, "Belge henüz onaylanmadığı için tamamlanamaz.");

            if (string.IsNullOrWhiteSpace(belge.GoogleFormUrl))
            {
                belge.GoogleFormSonuc = "Öğrenci henüz Google Form bağlantısını girmedi.";
                await _db.SaveChangesAsync(ct);
                return new TamamlamaSonucu(false, belge.GoogleFormSonuc);
            }

            var ogrenci = await _db.Ogrenciler.FirstOrDefaultAsync(x => x.Id == belge.OgrenciId, ct);

            if (ogrenci == null)
                return new TamamlamaSonucu(false, "Öğrenci bulunamadı.");

            var sonuc = await _googleForm.GonderAsync(ogrenci, belge, ct);

            belge.GoogleFormSonuc = sonuc.Mesaj;

            if (!sonuc.Basarili)
            {
                await _db.SaveChangesAsync(ct);
                return new TamamlamaSonucu(false, sonuc.Mesaj);
            }

            belge.GoogleFormGonderildi = true;
            belge.GoogleFormGonderimTarihi = DateTime.Now;
            belge.GoogleFormGonderilenVeri = System.Text.Json.JsonSerializer.Serialize(
                sonuc.GonderilenAlanlar ?? Array.Empty<GoogleFormGonderilenAlan>());
            belge.Durum = Ek16Belge.DurumTamamlandi;
            belge.TamamlanmaTarihi = DateTime.Now;

            await _db.SaveChangesAsync(ct);

            return new TamamlamaSonucu(true, "Belge tamamlandı ve Google Form'a kaydedildi.");
        }
    }
}