
using Microsoft.EntityFrameworkCore;
using StajEvrakDogrulama.Models;

namespace StajEvrakDogrulama.Data
{
    public class VeritabaniBaglami : DbContext
    {
        public VeritabaniBaglami(
            DbContextOptions<VeritabaniBaglami> options)
            : base(options)
        {
        }

        public DbSet<User> Kullanicilar { get; set; }

        public DbSet<Ogrenci> Ogrenciler { get; set; }

        public DbSet<Yonetici> Yoneticiler { get; set; }

        public DbSet<Ek16Belge> Ek16Belgeler { get; set; }

        public DbSet<GirisLogu> GirisLoglari { get; set; }

        public DbSet<BelgeDosyaIcerigi> BelgeDosyaIcerikleri { get; set; }

    }   
}// c# snıflarımızla veritabanı arasında bağlantı kurmak için DbContext sınıfını kullanıyoruz. Bu sınıf, veritabanı işlemlerini yönetmek için gerekli olan tüm özellikleri ve yöntemleri sağlar.
