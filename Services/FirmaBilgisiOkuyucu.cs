using System.Text.RegularExpressions;

namespace StajEvrakDogrulama.Services;

public static class FirmaBilgisiOkuyucu
{
    public static string Ad(string? metin) => Alan(metin,
        @"firma(?:[ \t]+ad[ıiİI])?|[iİıI]şletme[ \t]+ad[ıiİI]|[iİıI]şyeri[ \t]+ad[ıiİI]");

    public static string Adres(string? metin) => Alan(metin,
        @"firma[ \t]+adresi|[iİıI]şletme[ \t]+adresi|[iİıI]şyeri[ \t]+adresi");

    private static string Alan(string? metin, string etiket)
    {
        if (string.IsNullOrWhiteSpace(metin)) return "";
        var eslesme = Regex.Match(metin,
            @"^[ \t]*(?:" + etiket + @")[ \t]*:[ \t]*(?<deger>[^\r\n]{1,200})",
            RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return eslesme.Success ? eslesme.Groups["deger"].Value.Trim() : "";
    }
}
