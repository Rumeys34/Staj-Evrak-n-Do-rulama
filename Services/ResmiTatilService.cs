namespace StajEvrakDogrulama.Services
{
    public static class ResmiTatilService
    {
        private static readonly (int Ay, int Gun)[] SabitTatiller =
        {
            (1, 1), (4, 23), (5, 1), (5, 19), (7, 15), (8, 30), (10, 29)
        };

        // Dinî bayramlar: (başlangıç, gün sayısı). Yeni yıllar için buraya ekle.
        private static readonly (DateTime Baslangic, int GunSayisi)[] DiniBayramlar =
        {
            (new DateTime(2025, 3, 30), 3), (new DateTime(2025, 6, 6), 4),
            (new DateTime(2026, 3, 20), 3), (new DateTime(2026, 5, 27), 4),
            (new DateTime(2027, 3, 9), 3),  (new DateTime(2027, 5, 16), 4)
        };

        public static HashSet<DateTime> TatilGunleri(int yil)
        {
            var sonuc = new HashSet<DateTime>();

            foreach (var (ay, gun) in SabitTatiller)
                sonuc.Add(new DateTime(yil, ay, gun));

            foreach (var (baslangic, gunSayisi) in DiniBayramlar)
                for (var i = 0; i < gunSayisi; i++)
                {
                    var tarih = baslangic.AddDays(i);
                    if (tarih.Year == yil) sonuc.Add(tarih.Date);
                }

            return sonuc;
        }

        public static int StajGunuHesapla(
            DateTime baslangic,
            DateTime bitis,
            IReadOnlyCollection<DayOfWeek> secilenGunler)
        {
            if (bitis < baslangic || secilenGunler.Count == 0) return 0;

            var secim = new HashSet<DayOfWeek>(secilenGunler);
            var onbellek = new Dictionary<int, HashSet<DateTime>>();
            var sayac = 0;

            for (var gun = baslangic.Date; gun <= bitis.Date; gun = gun.AddDays(1))
            {
                if (!secim.Contains(gun.DayOfWeek)) continue;

                if (!onbellek.TryGetValue(gun.Year, out var tatiller))
                {
                    tatiller = TatilGunleri(gun.Year);
                    onbellek[gun.Year] = tatiller;
                }

                if (tatiller.Contains(gun)) continue;
                sayac++;
            }

            return sayac;
        }
    }
}