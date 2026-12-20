using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using StajEvrakDogrulama.Models;

namespace StajEvrakDogrulama.Services
{
    public sealed record GoogleFormSoru(long GirisId, string Baslik, int Tur, bool Zorunlu);

    public sealed record GoogleFormBilgi(
        bool Gecerli,
        string Mesaj,
        string FormYanitUrl,
        IReadOnlyList<GoogleFormSoru> Sorular,
        IReadOnlyList<KeyValuePair<string, string>>? GizliAlanlar = null);
    public sealed record GoogleFormSonucu(
    bool Basarili,
    string Mesaj,
    IReadOnlyList<GoogleFormGonderilenAlan>? GonderilenAlanlar = null);
    public sealed class GoogleFormService
    {
        private static readonly Regex FormIdRegex = new(
            @"/forms/d/e/(?<id>[A-Za-z0-9_\-]+)/",
            RegexOptions.Compiled);

        private readonly HttpClient _http;

        public GoogleFormService(HttpClient http)
        {
            _http = http;
            _http.Timeout = TimeSpan.FromSeconds(20);
        }

        // ---------------- URL DOĞRULAMA ----------------

        public static bool UrlBicimiGecerliMi(string? url)
        {
            if (string.IsNullOrWhiteSpace(url) ||
                !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
                return false;

            if (uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort ||
                !string.IsNullOrEmpty(uri.UserInfo))
                return false;

            var host = uri.Host.ToLowerInvariant();

            return (host == "forms.gle" && uri.AbsolutePath.Length > 1) ||
                   (host == "docs.google.com" &&
                    uri.AbsolutePath.StartsWith("/forms/d/", StringComparison.OrdinalIgnoreCase));
        }

        private async Task<HttpResponseMessage> GuvenliGetAsync(string url, CancellationToken ct)
        {
            var uri = new Uri(url.Trim());
            for (var i = 0; i < 6; i++)
            {
                if (!UrlBicimiGecerliMi(uri.AbsoluteUri))
                    throw new HttpRequestException("Form güvenli bir Google adresine yönlendirmiyor.");

                var yanit = await _http.GetAsync(uri, ct);
                if ((int)yanit.StatusCode is >= 300 and < 400 && yanit.Headers.Location != null)
                {
                    var hedef = new Uri(uri, yanit.Headers.Location);
                    yanit.Dispose();
                    uri = hedef;
                    continue;
                }
                return yanit;
            }
            throw new HttpRequestException("Form çok fazla yönlendirme içeriyor.");
        }

        public async Task<GoogleFormBilgi> DogrulaAsync(string? url, CancellationToken ct = default)
        {
            var bos = Array.Empty<GoogleFormSoru>();

            if (!UrlBicimiGecerliMi(url))
                return new GoogleFormBilgi(false,
                    "Geçerli bir Google Form bağlantısı girin " +
                    "(https://docs.google.com/forms/... veya https://forms.gle/...).",
                    string.Empty, bos);
            var kontrolUri = new Uri(url!.Trim());
            if (kontrolUri.Host.Equals("docs.google.com", StringComparison.OrdinalIgnoreCase) &&
                !kontrolUri.AbsolutePath.StartsWith("/forms/d/e/", StringComparison.OrdinalIgnoreCase))
                return new GoogleFormBilgi(false,
                    "Bu bir düzenleme bağlantısı. Formun gönderim (viewform) bağlantısını girin.",
                    string.Empty, bos);
            try
            {
                using var yanit = await GuvenliGetAsync(url!, ct);
                var sonUri = yanit.RequestMessage?.RequestUri;

                if (!yanit.IsSuccessStatusCode || sonUri == null)
                    return new GoogleFormBilgi(false,
                        $"Form açılamadı (HTTP {(int)yanit.StatusCode}).", string.Empty, bos);

                if (sonUri.Host.Contains("accounts.google.com", StringComparison.OrdinalIgnoreCase))
                    return new GoogleFormBilgi(false,
                        "Bu form Google hesabı girişi istiyor; otomatik doldurulamaz.",
                        string.Empty, bos);

                var html = await yanit.Content.ReadAsStringAsync(ct);
                var idEslesme = FormIdRegex.Match(sonUri.AbsolutePath);
                var veri = FbVeriCikar(html);

                if (!idEslesme.Success || veri == null)
                    return new GoogleFormBilgi(false,
                        "Bağlantı bir Google Form'a ait görünmüyor veya form kapalı.",
                        string.Empty, bos);

                var sorular = SorulariOku(veri.Value);
                var yanitUrl =
                    $"https://docs.google.com/forms/d/e/{idEslesme.Groups["id"].Value}/formResponse";

                return new GoogleFormBilgi(true, "Form bağlantısı geçerli.", yanitUrl, sorular,
                    GizliAlanlariOku(html));
            }
            catch (Exception ex) when (
                ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                return new GoogleFormBilgi(false, "Forma ulaşılamadı: " + ex.Message,
                    string.Empty, bos);
            }
        }

        // ---------------- FORMU DOLDUR VE GÖNDER ----------------

        public async Task<GoogleFormSonucu> GonderAsync(
            Ogrenci ogrenci, Ek16Belge belge, CancellationToken ct = default)
        {
            var bilgi = await DogrulaAsync(belge.GoogleFormUrl, ct);

            if (!bilgi.Gecerli)
                return new GoogleFormSonucu(false, bilgi.Mesaj);

            var degerler = DegerleriHazirla(ogrenci, belge);
            var alanlar = new List<KeyValuePair<string, string>>();
            var eslesmeyenZorunlular = new List<string>();
            var gonderilenler = new List<GoogleFormGonderilenAlan>();

            foreach (var soru in bilgi.Sorular)
            {
                var baslik = soru.Baslik.Trim();
                var deger = DegerBul(soru.Baslik, degerler);

                if (deger == null)
                {
                    if (soru.Zorunlu) eslesmeyenZorunlular.Add(soru.Baslik);
                    continue;
                }

                gonderilenler.Add(new GoogleFormGonderilenAlan(baslik, deger));

                if (soru.Tur is not (0 or 1 or 2 or 9))
                    return new GoogleFormSonucu(false,
                        $"'{baslik}' sorusunu kısa yanıt, paragraf veya tarih türüne çevirin.");

                // Tür 9 = tarih sorusu
                if (soru.Tur == 9)
                {
                    if (!DateTime.TryParseExact(deger, "dd.MM.yyyy", CultureInfo.InvariantCulture,
                            DateTimeStyles.None, out var tarih))
                        return new GoogleFormSonucu(false,
                            $"'{baslik}' tarihi gg.aa.yyyy biçiminde olmalıdır.");

                    alanlar.Add(new($"entry.{soru.GirisId}_year", tarih.Year.ToString()));
                    alanlar.Add(new($"entry.{soru.GirisId}_month", tarih.Month.ToString()));
                    alanlar.Add(new($"entry.{soru.GirisId}_day", tarih.Day.ToString()));
                }
                else
                {
                    alanlar.Add(new($"entry.{soru.GirisId}", deger));
                }
            }

            if (eslesmeyenZorunlular.Count > 0)
                return new GoogleFormSonucu(false,
                    "Formdaki şu zorunlu sütunlar için veri eşleştirilemedi: " +
                    string.Join(", ", eslesmeyenZorunlular));

            if (alanlar.Count == 0)
                return new GoogleFormSonucu(false,
                    "Formdaki hiçbir sütun belge bilgileriyle eşleştirilemedi.");

            if (bilgi.GizliAlanlar != null)
                alanlar.AddRange(bilgi.GizliAlanlar);

            try
            {
                using var icerik = new FormUrlEncodedContent(alanlar);
                using var yanit = await _http.PostAsync(bilgi.FormYanitUrl, icerik, ct);
                var govde = await yanit.Content.ReadAsStringAsync(ct);

                var basarili =
                    yanit.IsSuccessStatusCode &&
                    (govde.Contains("freebirdFormviewerViewResponseConfirmationMessage") ||
                    govde.Contains("Yanıtınız kaydedildi", StringComparison.OrdinalIgnoreCase) ||
                    govde.Contains("Your response has been recorded", StringComparison.OrdinalIgnoreCase) ||
                    govde.Contains("Yanıtınız kaydedilmiştir", StringComparison.OrdinalIgnoreCase));

                return basarili
                    ? new GoogleFormSonucu(true, "Belge bilgileri Google Form'a kaydedildi.", gonderilenler)
                    : new GoogleFormSonucu(false,
                        $"Google Form yanıtı kabul etmedi (HTTP {(int)yanit.StatusCode}). " +
                        "Form kapalı, giriş gerektiriyor veya doğrulama kuralı olabilir.");
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                return new GoogleFormSonucu(false, "Form gönderilemedi: " + ex.Message);
            }
        }

        // ---------------- SÜTUN EŞLEŞTİRME ----------------
        // Anahtarlar, soru başlığı normalize edilince (büyük harf, Türkçe karakter,
        // boşluk ve noktalama yok) içinde aranır. Form sütun adların farklıysa
        // yalnızca buradaki anahtarları değiştir.

        private static List<(string[] Anahtarlar, string Deger)> DegerleriHazirla(Ogrenci o, Ek16Belge b)
        {
            static string Tarih(DateTime? t) =>
                t?.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) ?? string.Empty;
            var kimlik = o.TcKimlikNo ?? string.Empty;
            var kimlikUyruk = kimlik.StartsWith("99") && !string.IsNullOrWhiteSpace(o.Uyruk)
                ? $"{kimlik} {o.Uyruk}" : kimlik;

            var firmaAdi = string.IsNullOrWhiteSpace(b.FirmaAdi)
                ? FirmaBilgisiOkuyucu.Ad(b.OcrMetni) : b.FirmaAdi;
            var firmaAdresi = FirmaBilgisiOkuyucu.Adres(b.OcrMetni);
            var isletme = string.Join(" - ",
                new[] { firmaAdi, firmaAdresi }.Where(x => !string.IsNullOrWhiteSpace(x)));

            return new List<(string[], string)>
            {
                (new[] { "ISLETME", "FIRMA", "ISYERI", "KURUM", "SIRKET" }, isletme),
                (new[] { "YURTDISI" }, "H"),
                (new[] { "SAGLIK" }, Ek17Service.SaglikRakami(o.SaglikYardimiDurumu)),
                (new[] { "DEVAMETMEDIGI" }, Ek17Service.DevamEtmedigiGunler(b)),
                (new[] { "ADSOYAD", "ADISOYADI", "ISIMSOYISIM" }, o.AdSoyad),
                (new[] { "OGRENCINO", "OGRENCINUMARASI", "OKULNO" }, o.OgrenciNo),
                (new[] { "TCKIMLIK", "KIMLIKNO" }, kimlikUyruk),
                (new[] { "BOLUM" }, o.Bolum),
                (new[] { "UYRUK" }, o.Uyruk),
                (new[] { "EPOSTA", "MAIL" }, o.Eposta),
                (new[] { "TELEFON", "GSM", "CEP" }, o.TelefonNo),
                (new[] { "ADRES" }, o.IkametgahAdresi),
                (new[] { "DOGUMTARIHI" }, Tarih(o.DogumTarihi)),
                (new[] { "BASLANGIC", "BASLAMA" }, Tarih(b.StajBaslangic)),
                (new[] { "BITIS" }, Tarih(b.StajBitis)),
                (new[] { "GUNSAYISI", "STAJGUN", "SURE" }, b.StajGunSayisi?.ToString() ?? string.Empty),
                (new[] { "MUHENDISSAYISI" }, b.MuhendisSayisi?.ToString() ?? string.Empty)
            };

            
        }

        private static string? DegerBul(
            string soruBasligi, List<(string[] Anahtarlar, string Deger)> degerler)
        {
            var normal = Normalize(soruBasligi);

            foreach (var (anahtarlar, deger) in degerler)
            {
                if (string.IsNullOrEmpty(deger)) continue;

                if (anahtarlar.Any(a => normal.Contains(a, StringComparison.Ordinal)))
                    return deger;
            }

            return null;
        }

        private static string Normalize(string metin)
        {
            var sb = new StringBuilder();

            foreach (var c in metin.ToUpperInvariant())
            {
                sb.Append(c switch
                {
                    'İ' or 'I' or 'ı' => 'I',
                    'Ş' => 'S',
                    'Ğ' => 'G',
                    'Ü' => 'U',
                    'Ö' => 'O',
                    'Ç' => 'C',
                    _ => c
                });
            }

            return Regex.Replace(sb.ToString(), @"[^A-Z0-9]", string.Empty);
        }

        // ---------------- FORM HTML'İNDEN SORULARI OKU ----------------

        private static IReadOnlyList<KeyValuePair<string, string>> GizliAlanlariOku(string html)
        {
            var izinli = new HashSet<string>(StringComparer.Ordinal)
            {
                "fvv", "partialResponse", "pageHistory", "fbzx", "submissionTimestamp"
            };
            var alanlar = new List<KeyValuePair<string, string>>();
            foreach (Match input in Regex.Matches(html, @"<input\b[^>]*>", RegexOptions.IgnoreCase))
            {
                var ad = Regex.Match(input.Value, """\bname\s*=\s*["']([^"']*)["']""", RegexOptions.IgnoreCase);
                var deger = Regex.Match(input.Value, """\bvalue\s*=\s*["']([^"']*)["']""", RegexOptions.IgnoreCase);
                if (!ad.Success || !deger.Success || !izinli.Remove(ad.Groups[1].Value))
                    continue;
                alanlar.Add(new(ad.Groups[1].Value, System.Net.WebUtility.HtmlDecode(deger.Groups[1].Value)));
            }
            return alanlar;
        }

        private static JsonElement? FbVeriCikar(string html)
        {
            const string isaret = "FB_PUBLIC_LOAD_DATA_ = ";

            var baslangic = html.IndexOf(isaret, StringComparison.Ordinal);
            if (baslangic < 0) return null;

            baslangic += isaret.Length;

            var bitis = html.IndexOf(";</script>", baslangic, StringComparison.Ordinal);
            if (bitis < 0) return null;

            using var belge = JsonDocument.Parse(html.Substring(baslangic, bitis - baslangic));

            return belge.RootElement.Clone();
        }

        private static IReadOnlyList<GoogleFormSoru> SorulariOku(JsonElement kok)
        {
            var sonuc = new List<GoogleFormSoru>();

            if (kok.ValueKind != JsonValueKind.Array || kok.GetArrayLength() < 2)
                return sonuc;

            var ikinci = kok[1];

            if (ikinci.ValueKind != JsonValueKind.Array || ikinci.GetArrayLength() < 2)
                return sonuc;

            var liste = ikinci[1];

            if (liste.ValueKind != JsonValueKind.Array)
                return sonuc;

            foreach (var oge in liste.EnumerateArray())
            {
                if (oge.ValueKind != JsonValueKind.Array || oge.GetArrayLength() < 5)
                    continue;

                var baslik = oge[1].ValueKind == JsonValueKind.String
                    ? oge[1].GetString() ?? string.Empty
                    : string.Empty;

                var tur = oge[3].ValueKind == JsonValueKind.Number ? oge[3].GetInt32() : -1;

                var cevaplar = oge[4];

                if (cevaplar.ValueKind != JsonValueKind.Array || cevaplar.GetArrayLength() == 0)
                    continue;

                var ilkCevap = cevaplar[0];

                if (ilkCevap.ValueKind != JsonValueKind.Array ||
                    ilkCevap.GetArrayLength() == 0 ||
                    ilkCevap[0].ValueKind != JsonValueKind.Number)
                    continue;

                var zorunlu =
                    ilkCevap.GetArrayLength() > 2 &&
                    ilkCevap[2].ValueKind == JsonValueKind.Number &&
                    ilkCevap[2].GetInt32() == 1;

                sonuc.Add(new GoogleFormSoru(ilkCevap[0].GetInt64(), baslik, tur, zorunlu));
            }

            return sonuc;
        }
    }
}
