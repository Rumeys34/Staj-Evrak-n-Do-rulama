namespace StajEvrakDogrulama.Models;

// Belge + ilgili öğrencinin özet bilgileri (listeleme için)
public sealed class BelgeSatiri
{
    public Ek16Belge Belge { get; init; } = new();
    public string AdSoyad { get; init; } = string.Empty;
    public string OgrenciNo { get; init; } = string.Empty;
    public string Bolum { get; init; } = string.Empty;
}

// Yönetici paneli filtreleri 
public sealed class AdminFiltre
{
    public string? Arama { get; set; }
    public string? Durum { get; set; }
    public string? Bolum { get; set; }
    public DateTime? Baslangic { get; set; }
    public DateTime? Bitis { get; set; }

    // "belgeler" , "tamamlanan" veya "ogrenciler"
    public string? Sekme { get; set; }
}

public sealed class AdminDashboardViewModel
{
    public IReadOnlyList<Ogrenci> Students { get; init; } = [];
    public IReadOnlyList<BelgeSatiri> Belgeler { get; init; } = [];
    public IReadOnlyList<BelgeSatiri> Tamamlananlar { get; init; } = [];
    public AdminFiltre Filtre { get; init; } = new();
    public IReadOnlyDictionary<string, int> DurumSayilari { get; init; } =
        new Dictionary<string, int>();
    public int ToplamBelge { get; init; }
    public IReadOnlyList<string> Bolumler { get; init; } = [];
}