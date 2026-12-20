namespace StajEvrakDogrulama.Models
{
    // Google Form'a gönderilen tek bir sütun ve değeri.
    public sealed record GoogleFormGonderilenAlan(string Sutun, string Deger);
}