using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace StajEvrakDogrulama.Services;

/// <summary>
/// Gemini API ile el yazısı dahil görüntüdeki metni okur (IGorselMetinOkuyucu uygulaması).
/// API anahtarı kodda tutulmaz: STAJ_GEMINI_KEY ortam değişkeninden okunur.
/// İsteğe bağlı: STAJ_GEMINI_MODEL ile model adı değiştirilebilir.
/// Anahtar yoksa ya da çağrı başarısız olursa null döner, sistem Tesseract'a geçer.
/// </summary>
public sealed class GeminiOkuyucu : IGorselMetinOkuyucu
{
    private const string AnahtarDegiskeni = "STAJ_GEMINI_KEY";
    private const string ModelDegiskeni = "STAJ_GEMINI_MODEL";
    private const string VarsayilanModel = "gemini-3.8-flash";

    // Modelin metni "düzeltmesini" istemiyoruz: veritabanıyla karşılaştırma yapılacağı için
    // belgede ne yazıyorsa aynen yazması gerekir.
    private const string Istem =
        "Bu görüntü, el yazısıyla doldurulmuş olabilen bir staj kabul formudur (Ek-16). " +
        "Görüntüdeki tüm metni, el yazısı alanlar dahil, göründüğü gibi yaz. " +
        "Tablolardaki her alanın etiketini ve değerini aynı satırda yan yana yaz. " +
        "Yazım hatası düzeltme, eksik bilgi tamamlama, hiçbir şey uydurma. " +
        "Okunamayan yeri [okunamadı] olarak işaretle. " +
        "Boş bırakılmış alanları boş bırak. Açıklama ya da yorum ekleme, yalnızca metni ver.";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(100) };

    private readonly string? _anahtar = Environment.GetEnvironmentVariable(AnahtarDegiskeni);
    private readonly string _model;

    public GeminiOkuyucu()
    {
        var model = Environment.GetEnvironmentVariable(ModelDegiskeni);
        _model = string.IsNullOrWhiteSpace(model) ? VarsayilanModel : model.Trim();
    }

    public string Ad => $"Gemini ({_model})";

    public bool Kullanilabilir => !string.IsNullOrWhiteSpace(_anahtar);

    public string? Oku(string resimYolu)
    {
        if (!Kullanilabilir) return null;

        try
        {
            var govde = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new object[]
                        {
                            new { text = Istem },
                            new
                            {
                                inline_data = new
                                {
                                    mime_type = MimeTuru(resimYolu),
                                    data = Convert.ToBase64String(File.ReadAllBytes(resimYolu))
                                }
                            }
                        }
                    }
                },
                generationConfig = new { temperature = 0 }
            };

            var adres =
                $"https://generativelanguage.googleapis.com/v1beta/models/{_model}:generateContent";

            using var istek = new HttpRequestMessage(HttpMethod.Post, adres)
            {
                Content = JsonContent.Create(govde)
            };
            istek.Headers.Add("x-goog-api-key", _anahtar);

            using var yanit = Http.SendAsync(istek).GetAwaiter().GetResult();
            var icerik = yanit.Content.ReadAsStringAsync().GetAwaiter().GetResult();

            if (!yanit.IsSuccessStatusCode)
            {
                var ozet = icerik.Length > 300 ? icerik[..300] : icerik;
                Console.Error.WriteLine(
                    $"[OCR] Gemini hata verdi ({(int)yanit.StatusCode}): {ozet} -> Tesseract kullanılacak.");
                return null;
            }

            using var belge = JsonDocument.Parse(icerik);
            if (!belge.RootElement.TryGetProperty("candidates", out var adaylar) ||
                adaylar.GetArrayLength() == 0)
                return null;

            var parcalar = adaylar[0].GetProperty("content").GetProperty("parts");
            var sb = new StringBuilder();
            foreach (var parca in parcalar.EnumerateArray())
            {
                if (parca.TryGetProperty("text", out var metin))
                    sb.AppendLine(metin.GetString());
            }

            var sonuc = Temizle(sb.ToString());
            
            if (sonuc.Length == 0) return null;

            Console.WriteLine($"[OCR] Metin {Ad} ile okundu.");
            return sonuc;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[OCR] Gemini çağrısı başarısız: {ex.Message} -> Tesseract kullanılacak.");
            return null;
        }
    }
    private static string Temizle(string s)
    {
        s = Regex.Replace(s, @"\[([^\]]+)\]\([^)]*\)", "$1");   // [metin](bağlantı) -> metin
        s = s.Replace("**", "").Replace("`", "");
        s = Regex.Replace(s, @"(?m)^\s*(?:[*\-•]|#+)\s*", "");   // madde işareti ve başlık
        s = Regex.Replace(s, @"(?m)^\s*-{3,}\s*$", "");          // --- çizgileri
        return s.Trim();
    }

    private static string MimeTuru(string yol) =>
        Path.GetExtension(yol).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            _ => "image/png"
        };
}