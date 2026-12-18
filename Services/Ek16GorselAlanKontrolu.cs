using System.Text.Json;
using SkiaSharp;

namespace StajEvrakDogrulama.Services;

// Boş resmi şablona göre yalnızca eklenen işaretlerin varlığını ölçer.
// İşaretin gerçek bir imza veya kaşe olduğunu doğrulamaz.
public static class Ek16GorselAlanKontrolu
{
    public sealed record Alan(int Sayfa, double X, double Y, double Genislik, double Yukseklik);
    public sealed record Kalip(string Referans, Alan Imza, Alan Kase, double Esik = 0.015);
    public sealed record Sonuc(bool? ImzaVar, bool? KaseVar, string Mesaj);

    public static Sonuc KontrolEt(string dosya, string uzanti)
    {
        var ayarYolu = Environment.GetEnvironmentVariable("STAJ_EK16_GORSEL_KALIP");
        if (string.IsNullOrWhiteSpace(ayarYolu))
            return new(null, null, "İmza ve kaşe için görsel şablon tanımlı değil; yönetici kontrolü gerekli.");

        try
        {
            var kalip = JsonSerializer.Deserialize<Kalip>(File.ReadAllText(ayarYolu),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                ?? throw new InvalidDataException("Şablon ayarı boş.");
            if (kalip.Esik <= 0 || kalip.Esik >= 1)
                throw new InvalidDataException("Eşik 0 ile 1 arasında olmalıdır.");
            var referans = Path.GetFullPath(kalip.Referans, Path.GetDirectoryName(Path.GetFullPath(ayarYolu))!);
            bool AlanVar(Alan alan)
            {
                if (alan.Sayfa < 0 || alan.X < 0 || alan.Y < 0 || alan.Genislik <= 0)
                    throw new InvalidDataException("Geçersiz alan.");
                using var referansSayfa = SayfaOku(referans, Path.GetExtension(referans), alan.Sayfa);
                using var belgeSayfa = SayfaOku(dosya, uzanti, alan.Sayfa);
                return EklenenMurekkepOrani(referansSayfa, belgeSayfa, alan) >= kalip.Esik;
            }
            var imza = AlanVar(kalip.Imza);
            var kase = AlanVar(kalip.Kase);
            return new(imza, kase, $"Görsel alan kontrolü — imza işareti: {(imza ? "var" : "yok")}, kaşe işareti: {(kase ? "var" : "yok")}. İşaretlerin geçerliliği yönetici tarafından kontrol edilir.");
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or InvalidDataException or JsonException or NotSupportedException)
        {
            return new(null, null, "Görsel alanlar değerlendirilemedi; şablon ve belge yönetici tarafından kontrol edilmeli.");
        }
    }

    private static SKBitmap SayfaOku(string yol, string uzanti, int sayfa)
    {
        if (uzanti.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            using var stream = File.OpenRead(yol);
            return PDFtoImage.Conversion.ToImage(stream, new Index(sayfa));
        }
        if (sayfa != 0) throw new InvalidDataException("Görüntü tek sayfalıdır.");
        return SKBitmap.Decode(yol) ?? throw new InvalidDataException("Görüntü okunamadı.");
    }

    public static double EklenenMurekkepOrani(SKBitmap bos, SKBitmap dolu, Alan alan)
    {
        if (alan.X < 0 || alan.Y < 0 || alan.Genislik <= 0 || alan.Yukseklik <= 0 ||
            alan.X + alan.Genislik > 1 || alan.Y + alan.Yukseklik > 1)
            throw new InvalidDataException("Alan koordinatları 0–1 aralığında olmalıdır.");
        var eklenen = 0;
        var toplam = 0;
        for (var y = (int)(alan.Y * bos.Height); y < (int)((alan.Y + alan.Yukseklik) * bos.Height); y++)
        for (var x = (int)(alan.X * bos.Width); x < (int)((alan.X + alan.Genislik) * bos.Width); x++)
        {
            var a = bos.GetPixel(x, y);
            var b = dolu.GetPixel(Math.Min(dolu.Width - 1, x * dolu.Width / bos.Width),
                Math.Min(dolu.Height - 1, y * dolu.Height / bos.Height));
            static double Aydinlik(SKColor c) => (c.Red * 0.299 + c.Green * 0.587 + c.Blue * 0.114);
            if (Aydinlik(a) - Aydinlik(b) > 55 && Aydinlik(b) < 170) eklenen++;
            toplam++;
        }
        return toplam == 0 ? 0 : (double)eklenen / toplam;
    }
}
