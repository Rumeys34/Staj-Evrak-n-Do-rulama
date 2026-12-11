namespace StajEvrakDogrulama.Models
{
    // Başarılı / başarısız tüm giriş denemelerinin kaydı (Doküman 4.1)
    public class GirisLogu
    {
        public int Id { get; set; }

        public string KullaniciAdi { get; set; } = string.Empty;

        public bool Basarili { get; set; }

        public string Aciklama { get; set; } = string.Empty;

        public string IpAdresi { get; set; } = string.Empty;

        public DateTime Tarih { get; set; } = DateTime.Now;
    }
}
