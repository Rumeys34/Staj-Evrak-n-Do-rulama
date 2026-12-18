using DocumentFormat.OpenXml.Wordprocessing;
using DocumentFormat.OpenXml.Packaging;
using System.Text;
using System.Text.RegularExpressions;

namespace StajEvrakDogrulama.Services;

public static class Ek16DocxOkuyucu
{
    public static Ek16GorselAlanKontrolu.Sonuc GorseliKontrolEt(string dosya)
    {
        using var document = WordprocessingDocument.Open(dosya, false);
        var tablolar = document.MainDocumentPart?.Document?.Body?.Elements<Table>().ToArray();
        if (tablolar == null || tablolar.Length < 4 ||
            !tablolar[2].InnerText.Contains("Kaşe", StringComparison.OrdinalIgnoreCase))
            return new(null, null, "Word şablonunun imza/kaşe alanı tanınamadı; yönetici kontrolü gerekli.");
        var alanlar = tablolar[2].Elements<TableRow>()
            .Select(r => r.Elements<TableCell>().Skip(2).FirstOrDefault()).Where(c => c != null);
        var gorselVar = alanlar.Any(c => c!.Descendants<Drawing>().Any() || c.Descendants<Picture>().Any());
        return gorselVar
            ? new(null, null, "İmza/kaşe alanında görsel bulundu. Her iki işaretin geçerliliği yönetici tarafından kontrol edilir.")
            : new(false, false, "İmza/kaşe alanında gömülü görsel bulunamadı. Belge düzeltilmelidir.");
    }

    // Ek-16 tablolarındaki etiket ve değer hücrelerini birlikte okur.
    // Tanınmayan Word düzenlerinde paragraf metnine geri döner.
    public static string MetniOku(Body body)
    {
        var tablolar = body.Elements<Table>().ToArray();
        static string Sade(string text) => Regex.Replace(
            text.ToUpperInvariant().Replace("İ", "I").Replace("ı", "I").Replace("Ş", "S")
                .Replace("Ğ", "G").Replace("Ü", "U").Replace("Ö", "O").Replace("Ç", "C").Replace("Â", "A"),
            "[^A-Z0-9]", "");
        static string Hucre(TableCell c) => string.Join(" ", c.Descendants<Paragraph>().Select(p => p.InnerText)).Trim();
        if (tablolar.Length < 4 ||
            !Sade(tablolar[0].InnerText).Contains("OGRENCINUMARASI") ||
            !Sade(tablolar[1].InnerText).Contains("MUHENDISSAYISI") ||
            !Sade(tablolar[2].InnerText).Contains("IMZAKASE"))
            return string.Join(Environment.NewLine, body.Descendants<Paragraph>().Select(p => p.InnerText));

        var sb = new StringBuilder();
        void Ekle(string etiket, string deger)
        {
            if (!string.IsNullOrWhiteSpace(deger)) sb.AppendLine(etiket + " " + deger);
        }
        foreach (var tablo in tablolar.Take(3))
        foreach (var row in tablo.Elements<TableRow>())
        {
            var cells = row.Elements<TableCell>().ToArray();
            for (var i = 0; i + 1 < cells.Length; i += 2)
            {
                var etiket = Sade(Hucre(cells[i]));
                var deger = Hucre(cells[i + 1]);
                if (tablo == tablolar[0])
                {
                    var ad = etiket switch
                    {
                        "TCKIMLIKNO UYRUGU" => "TC KIMLIK NO",
                        "TCKIMLKNOUYRUGU" or "TCKIMLIKNOUYRUGU" => "TC KIMLIK NO",
                        "ADISOYADI" => "AD SOYAD",
                        "DOGUMTARIHI" => "DOGUM TARIHI",
                        "OGRENCINUMARASI" => "OGRENCI NO",
                        "EPOSTAADRESITELEFONNO" => "EPOSTA TELEFON",
                        "IKAMETGAHADRESI" => "IKAMETGAH ADRESI",
                        "BOLUMU" => "BOLUM",
                        "DAHAONCEYAPTIGISTAJGUNSAYISI" => "ONCEKI STAJ GUN SAYISI",
                        "OGRETIMYILI" => "OGRETIM YILI",
                        _ => ""
                    };
                    if (ad.Length > 0) Ekle(ad, deger);
                    if (etiket == "IKAMETGAHADRESI") sb.AppendLine("SAGLIK YARDIM STATUSU");
                }
                else if (tablo == tablolar[1])
                {
                    var ad = etiket switch
                    {
                        "ADI" => "Firma:",
                        "HIZMETALANI" => "Hizmet alani",
                        "TELEFONNO" => "Firma telefon",
                        "EPOSTAADRESI" => "Firma eposta",
                        "STAJBASLAMATARIHI" => "STAJ BASLANGIC TARIHI",
                        "STAJBITISTARIHI" => "STAJ BITIS TARIHI",
                        "STAJGUNSAYISI" => "STAJ GUN SAYISI",
                        "MUHENDISSAYISI" => "MUHENDIS SAYISI",
                        "ADRESBILGISI" => "Firma adresi:",
                        _ => ""
                    };
                    if (ad.Length > 0) Ekle(ad, deger);
                }
                else
                {
                    var ad = etiket switch
                    {
                        "ADISOYADI" => "Isveren Ad Soyad",
                        "GOREVUNVANI" => "Isveren Unvan",
                        "EPOSTAADRESI" => "Isveren eposta",
                        "TELEFONNO" => "Isveren telefon",
                        _ => ""
                    };
                    if (ad.Length > 0) Ekle(ad, deger);
                }
            }
        }
        var onay = tablolar[3].Elements<TableRow>().FirstOrDefault()?.Elements<TableCell>().ToArray();
        if (onay is { Length: >= 2 })
        {
            var sol = Hucre(onay[0]);
            var bitis = sol.IndexOf("arz ederim", StringComparison.OrdinalIgnoreCase);
            var kalan = bitis < 0 ? sol : sol[(bitis + "arz ederim".Length)..];
            sb.AppendLine("ARZ EDERIM");
            sb.AppendLine(kalan);
            sb.AppendLine(Hucre(onay[1]));
            if (onay.Any(c => c.Descendants<Drawing>().Any())) sb.AppendLine("DOLU");
        }
        return sb.ToString();
    }
}
