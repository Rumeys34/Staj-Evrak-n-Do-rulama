using System.Net.Http.Json;
using System.Text.Json;

namespace StajEvrakDogrulama.Services;

/// <summary>
/// Görüntüden metin okuyan sağlayıcıların ortak sözleşmesi (soyutlama).
/// Tesseract ve bulut tabanlı el yazısı okuyucu aynı şekilde kullanılır (çok biçimlilik).
/// </summary>
public interface IGorselMetinOkuyucu
{
    string Ad { get; }

    /// <summary>Sağlayıcı şu an kullanılabilir mi? (ör. API anahtarı tanımlı mı)</summary>
    bool Kullanilabilir { get; }

    /// <summary>Metni döndürür. Okuyamazsa null döner, çağıran yerel OCR'a geçer.</summary>
    string? Oku(string resimYolu);
}

/// <summary>
/// Google Cloud Vision DOCUMENT_TEXT_DETECTION ile el yazısını da okuyan görüntü işleme API'si.
/// API anahtarı kodda tutulmaz: STAJ_GOOGLE_VISION_KEY ortam değişkeninden okunur.
/// Anahtar yoksa sağlayıcı devre dışıdır ve sistem Tesseract ile çalışmaya devam eder.
/// </summary>
public sealed class GoogleVisionOkuyucu : IGorselMetinOkuyucu
{
    private const string AnahtarDegiskeni = "STAJ_GOOGLE_VISION_KEY";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

    private readonly string? _anahtar =
        Environment.GetEnvironmentVariable(AnahtarDegiskeni);

    public string Ad => "Google Cloud Vision (el yazısı destekli)";

    public bool Kullanilabilir => !string.IsNullOrWhiteSpace(_anahtar);

    public string? Oku(string resimYolu)
    {
        if (!Kullanilabilir) return null;

        try
        {
            var govde = new
            {
                requests = new[]
                {
                    new
                    {
                        image = new { content = Convert.ToBase64String(File.ReadAllBytes(resimYolu)) },
                        features = new[] { new { type = "DOCUMENT_TEXT_DETECTION" } },
                        imageContext = new { languageHints = new[] { "tr", "en" } }
                    }
                }
            };

            var adres = $"https://vision.googleapis.com/v1/images:annotate?key={_anahtar}";

            using var yanit = Http.PostAsJsonAsync(adres, govde).GetAwaiter().GetResult();
            var icerik = yanit.Content.ReadAsStringAsync().GetAwaiter().GetResult();

            if (!yanit.IsSuccessStatusCode)
            {
                Console.Error.WriteLine($"[OCR] Google Vision hata verdi: {(int)yanit.StatusCode}. Tesseract kullanılacak.");
                return null;
            }

            using var belge = JsonDocument.Parse(icerik);
            var yanitlar = belge.RootElement.GetProperty("responses");
            if (yanitlar.GetArrayLength() == 0) return null;

            var ilk = yanitlar[0];
            if (ilk.TryGetProperty("error", out _)) return null;

            if (ilk.TryGetProperty("fullTextAnnotation", out var tam) &&
                tam.TryGetProperty("text", out var metin))
            {
                Console.WriteLine("[OCR] Metin Google Vision ile okundu.");
                return metin.GetString();
            }

            return null;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[OCR] Google Vision çağrısı başarısız: {ex.Message}. Tesseract kullanılacak.");
            return null;
        }
    }
}