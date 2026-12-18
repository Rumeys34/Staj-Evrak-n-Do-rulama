using System.Text.RegularExpressions;

namespace StajEvrakDogrulama.Services
{
    /// <summary>
    /// Proje dokümanı Bölüm 6.1 ve 6.2: alan format kontrolleri.
    /// Durumsuz (static) yardımcı sınıf; her metot (uygun mu, açıklama) döner.
    /// </summary>
    public static class AlanFormatKontrolleri
    {
        // 6.2 TC / Yabancı kimlik
        public static (bool Uygun, string Mesaj) KimlikNo(string? no, string? uyruk)
        {
            var n = no ?? string.Empty;

            if (n.Length != 11 || !n.All(c => c is >= '0' and <= '9'))
                return (false, "Kimlik numarası 11 haneli ve yalnızca rakamlardan oluşmalıdır.");

            var ulke = (uyruk ?? "").Trim().ToUpperInvariant()
                .Replace("İ", "I").Replace("Ü", "U").Replace("Ç", "C");
            var yabanci = ulke.Length > 0 && !ulke.StartsWith("T.C", StringComparison.Ordinal)
                && !ulke.StartsWith("TC", StringComparison.Ordinal)
                && !ulke.StartsWith("TURK", StringComparison.Ordinal);

            if (yabanci)
            {
                return n.StartsWith("99")
                    ? (true, "Yabancı kimlik numarası formatı uygun.")
                    : (false, "Yabancı uyruklu öğrencinin numarası 99 ile başlamalıdır.");
            }

            if (n[0] == '0')
                return (false, "T.C. kimlik numarasının ilk hanesi 0 olamaz.");

            // İsteğe bağlı algoritma kontrolü
            var d = n.Select(c => c - '0').ToArray();
            var tekler = d[0] + d[2] + d[4] + d[6] + d[8];
            var ciftler = d[1] + d[3] + d[5] + d[7];
            var d10 = (((tekler * 7) - ciftler) % 10 + 10) % 10;
            var d11 = d.Take(10).Sum() % 10;

            return d10 == d[9] && d11 == d[10]
                ? (true, "T.C. kimlik numarası formatı ve algoritması uygun.")
                : (false, "T.C. kimlik numarası algoritma kontrolünden geçemedi.");
        }

        // 6.1 Telefon: +90 xxx xxx xx xx
        public static (bool Uygun, string Mesaj) Telefon(string? hamTelefon)
        {
            if (string.IsNullOrWhiteSpace(hamTelefon))
                return (false, "Telefon numarası bulunamadı.");

            var rakam = Regex.Replace(hamTelefon, @"\D", "");

            if (rakam.Length == 12 && rakam.StartsWith("90")) rakam = rakam[2..];
            else if (rakam.Length == 11 && rakam.StartsWith("0")) rakam = rakam[1..];

            if (rakam.Length != 10 || rakam[0] != '5')
                return (false, "Telefon geçerli bir cep numarası değil.");

            var bicim = $"+90 {rakam[..3]} {rakam.Substring(3, 3)} {rakam.Substring(6, 2)} {rakam.Substring(8, 2)}";

            // Belgede yazıldığı haliyle bu biçimde mi?
            var belgedeDogruBicim =
                Regex.IsMatch(hamTelefon, @"\+90\s\d{3}\s\d{3}\s\d{2}\s\d{2}");

            return belgedeDogruBicim
                ? (true, "Telefon '+90 xxx xxx xx xx' biçiminde.")
                : (false, $"Telefon '+90 xxx xxx xx xx' biçiminde olmalıdır. Örnek: {bicim}");
        }

        // 6.1 E-posta
        public static (bool Uygun, string Mesaj) Eposta(string? eposta)
        {
            if (string.IsNullOrWhiteSpace(eposta))
                return (false, "E-posta adresi bulunamadı.");

            return Regex.IsMatch(eposta.Trim(),
                    @"^[A-Za-z0-9._%+\-]+@[A-Za-z0-9\-]+(\.[A-Za-z0-9\-]+)*\.[A-Za-z]{2,}$")
                ? (true, "E-posta biçimi geçerli.")
                : (false, "E-posta geçerli formatta değil (ad@alanadi.uzanti).");
        }

        // 6.1 Adres: Mahalle, Cadde/Sokak, Bina No, Daire No, İlçe/İl
        public static (bool Uygun, string Mesaj) Adres(string? adres)
        {
            if (string.IsNullOrWhiteSpace(adres))
                return (false, "Adres boş.");

            // Harfler arası boşluklu yazım ("A h m e t") için fazla boşlukları sadeleştir
            var a = Regex.Replace(adres, @"\s+", " ").ToLowerInvariant()
                .Replace("ı", "i").Replace("ş", "s").Replace("ğ", "g")
                .Replace("ü", "u").Replace("ö", "o").Replace("ç", "c");

            var eksik = new List<string>();

            if (!Regex.IsMatch(a, @"mah|mh\.")) eksik.Add("mahalle");
            if (!Regex.IsMatch(a, @"cad|sok|sk\.|cd\.|bulvar|bulv")) eksik.Add("cadde/sokak");
            if (!Regex.IsMatch(a, @"no\s*[:.]?\s*\d+")) eksik.Add("bina no");
            if (!Regex.IsMatch(a, @"(?:daire(?:\s*no)?|d\s*[:.])\s*[:.]?\s*\d+")) eksik.Add("daire no");
            if (!Regex.IsMatch(a, @"[a-z]+\s*/\s*[a-z]+\s*$")) eksik.Add("ilçe/il");

            var siralar = new[] { @"mah|mh\.", @"cad|sok|sk\.|cd\.|bulvar|bulv",
                @"no\s*[:.]?\s*\d+", @"(?:daire(?:\s*no)?|d\s*[:.])\s*[:.]?\s*\d+", @"[a-z]+\s*/\s*[a-z]+\s*$" }
                .Select(p => Regex.Match(a, p)).ToArray();
            if (eksik.Count == 0 && siralar.Zip(siralar.Skip(1), (onceki, sonraki) => onceki.Index < sonraki.Index).Any(uygun => !uygun))
                eksik.Add("alan sırası");

            return eksik.Count == 0
                ? (true, "Adres tam görünüyor (mahalle, cadde/sokak, bina no, daire no, ilçe/il).")
                : (false, "Adreste eksik/hatalı kısım: " + string.Join(", ", eksik) +
                          ". Beklenen sıra: Mahalle, Cadde/Sokak, Bina No, Daire No, İlçe/İl.");
        }
    }
}
