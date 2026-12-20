namespace StajEvrakDogrulama.Models
{
    public class BelgeDosyaIcerigi
    {
        public int Id { get; set; }
        public int Ek16BelgeId { get; set; }
        public Ek16Belge Belge { get; set; } = null!;
        public byte[] Icerik { get; set; } = Array.Empty<byte>();
    }
}