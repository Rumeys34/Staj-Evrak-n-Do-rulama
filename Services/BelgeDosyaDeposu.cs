namespace StajEvrakDogrulama.Services;

public static class BelgeDosyaDeposu
{
    public static string Klasor(IWebHostEnvironment env) =>
        Path.Combine(env.ContentRootPath, "App_Data", "belgeler");

    public static string Yol(IWebHostEnvironment env, string kayitliYol)
    {
        // Eski kayıtlar wwwroot altında tutulmuş olabilir.
        const string eskiOnEk = "/uploads/ek16/";
        if (kayitliYol.StartsWith(eskiOnEk, StringComparison.Ordinal))
        {
            var ad = kayitliYol[eskiOnEk.Length..];
            DosyaAdiniDogrula(ad);
            return Path.Combine(env.ContentRootPath, "wwwroot", "uploads", "ek16", ad);
        }

        DosyaAdiniDogrula(kayitliYol);
        return Path.Combine(Klasor(env), kayitliYol);
    }

    private static void DosyaAdiniDogrula(string ad)
    {
        if (string.IsNullOrWhiteSpace(ad) || ad != Path.GetFileName(ad) ||
            ad.Contains('/') || ad.Contains('\\') || ad is "." or "..")
            throw new InvalidDataException("Geçersiz belge yolu.");
    }
}
