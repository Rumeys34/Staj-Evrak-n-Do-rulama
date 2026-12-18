"""Generate report figures using the current application structure."""
from pathlib import Path
from html import escape

OUT = Path(__file__).parent


class Figure:
    def __init__(self, width, height, title):
        self.parts = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}">',
            '<defs><marker id="arrow" markerWidth="10" markerHeight="10" refX="9" refY="5" orient="auto"><path d="M0 0 L10 5 L0 10 Z" fill="#334155"/></marker>'
            '<marker id="triangle" markerWidth="14" markerHeight="14" refX="13" refY="7" orient="auto"><path d="M1 1 L13 7 L1 13 Z" fill="white" stroke="#334155"/></marker></defs>',
            f'<rect width="{width}" height="{height}" fill="white"/>']
        self.text(width / 2, 30, title, size=21, bold=True, anchor="middle")

    def text(self, x, y, text, size=15, bold=False, anchor="start"):
        self.parts.append(f'<text x="{x}" y="{y}" font-family="Arial, sans-serif" font-size="{size}" font-weight="{"bold" if bold else "normal"}" text-anchor="{anchor}" fill="#172033">{escape(str(text))}</text>')

    def box(self, x, y, w, h, lines, fill="#f1f5f9", radius=8):
        self.parts.append(f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{radius}" fill="{fill}" stroke="#334155" stroke-width="1.5"/>')
        for i, line in enumerate(lines):
            self.text(x+w/2, y+h/2 + (i-(len(lines)-1)/2)*20+5, line, anchor="middle")

    def ellipse(self, x, y, rx, ry, label):
        self.parts.append(f'<ellipse cx="{x}" cy="{y}" rx="{rx}" ry="{ry}" fill="#f1f5f9" stroke="#334155" stroke-width="1.5"/>')
        self.text(x, y+5, label, anchor="middle")

    def line(self, points, arrow="", dashed=False):
        path = "M" + " L".join(f"{x} {y}" for x, y in points)
        marker = f' marker-end="url(#{arrow})"' if arrow else ""
        dash = ' stroke-dasharray="6 5"' if dashed else ""
        self.parts.append(f'<path d="{path}" fill="none" stroke="#334155" stroke-width="1.6"{marker}{dash}/>')

    def diamond(self, x, y, w, h, lines):
        self.parts.append(f'<path d="M{x} {y-h/2} L{x+w/2} {y} L{x} {y+h/2} L{x-w/2} {y} Z" fill="#fff7ed" stroke="#334155" stroke-width="1.5"/>')
        for i, line in enumerate(lines):
            self.text(x, y+(i-(len(lines)-1)/2)*18+5, line, anchor="middle")

    def table(self, x, y, w, title, rows):
        h = 37 + 23*len(rows)
        self.parts.append(f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="#f8fafc" stroke="#334155" stroke-width="1.5"/>')
        self.parts.append(f'<rect x="{x}" y="{y}" width="{w}" height="35" fill="#dbeafe" stroke="#334155"/>')
        self.text(x+w/2, y+23, title, bold=True, anchor="middle")
        for i, row in enumerate(rows):
            self.text(x+12, y+55+23*i, row, size=14)
        return y+h

    def save(self, name):
        (OUT / name).write_text("".join(self.parts) + "</svg>\n", encoding="utf-8")


def use_case():
    f = Figure(940, 650, "UML kullanım senaryosu")
    f.parts.append('<rect x="200" y="55" width="535" height="565" rx="6" fill="none" stroke="#334155" stroke-width="1.5"/>')
    f.text(467, 78, "Staj Evrak Doğrulama", bold=True, anchor="middle")
    for x, y, label in [(92, 240, "Öğrenci"), (848, 370, "Yönetici")]:
        f.parts.append(f'<circle cx="{x}" cy="{y-35}" r="13" fill="white" stroke="#334155" stroke-width="2"/>')
        f.line([(x,y-22),(x,y+15),(x-21,y+44)])
        f.line([(x,y+15),(x+21,y+44)])
        f.line([(x-25,y-5),(x+25,y-5)])
        f.text(x,y+65,label,bold=True,anchor="middle")
    left = [(335,115,"Giriş yap"),(335,200,"Ek-16 yükle"),(335,285,"Günleri seç"),(335,370,"Raporu görüntüle"),(335,455,"Form bağlantısı gir")]
    right = [(600,115,"Giriş yap"),(600,200,"Öğrenci aktar"),(600,285,"Başvuruları filtrele"),(600,370,"Belgeyi incele"),(600,455,"Onayla / reddet"),(600,540,"Ek-17 oluştur")]
    for x,y,t in left+right: f.ellipse(x,y,100,25,t)
    for _,y,_ in left: f.line([(117,235),(235,y)])
    for _,y,_ in right: f.line([(823,365),(700,y)])
    f.save("01-kullanim-senaryosu.svg")


def flow():
    f = Figure(850, 1040, "Ek-16 kontrol ve tamamlama akışı")
    f.box(315,55,220,42,["Başla"],radius=22)
    f.box(290,120,270,48,["Giriş ve belge yükleme"])
    f.box(290,190,270,48,["Arka planda metin / OCR"])
    f.box(290,260,270,48,["Alan ve tarih kontrolleri"])
    f.diamond(425,365,300,88,["Kontroller","uygun mu?"])
    f.box(30,340,190,50,["Hatalı / eksik","raporu göster"],fill="#fee2e2")
    f.box(290,430,270,48,["Yönetici görsel incelemesi"])
    f.diamond(425,530,300,88,["İmza ve kaşe","uygun mu?"])
    f.box(30,505,190,50,["Düzeltme iste"],fill="#fee2e2")
    f.box(290,600,270,48,["Onaylandı"])
    f.box(290,675,270,48,["Google Form'a gönder"])
    f.diamond(425,780,300,88,["Gönderim","başarılı mı?"])
    f.box(635,755,185,50,["Onaylı kalır;","yeniden dene"],fill="#fff7ed")
    f.box(290,845,270,48,["Tamamlandı"])
    f.box(290,920,270,48,["Ek-17 üretilebilir"],radius=22)
    for a,b in [(97,120),(168,190),(238,260),(308,321),(409,430),(478,486),(574,600),(648,675),(723,736),(824,845),(893,920)]:
        f.line([(425,a),(425,b)],"arrow")
    f.line([(275,365),(220,365)],"arrow"); f.text(245,353,"Hayır",size=12,anchor="middle")
    f.line([(275,530),(220,530)],"arrow"); f.text(245,518,"Hayır",size=12,anchor="middle")
    f.line([(575,780),(635,780)],"arrow"); f.text(605,767,"Hayır",size=12,anchor="middle")
    f.text(438,422,"Evet",size=12); f.text(438,592,"Evet",size=12); f.text(438,838,"Evet",size=12)
    f.save("02-is-akisi.svg")


def classes():
    f = Figure(1040, 710, "UML sınıf diyagramı")
    f.table(40,65,310,"User",["Id, AdSoyad","KullaniciAdi, Eposta","SifreHash, Rol"])
    f.table(20,270,310,"Ogrenci",["OgrenciNo, TcKimlikNo","Bolum, Uyruk","DogumTarihi, TelefonNo","IkametgahAdresi"])
    f.table(355,270,250,"Yonetici",["YoneticiUnvani"])
    f.line([(175,270),(175,220),(195,220),(195,171)],"triangle")
    f.line([(480,270),(480,225),(275,225),(275,171)],"triangle")
    f.table(40,495,310,"Ek16Belge",["Id, OgrenciId, Durum","DosyaYolu, KontrolRaporu","StajBaslangic, StajBitis","GoogleFormUrl"])
    f.table(375,495,245,"StudentImportResult",["− _errors, _accounts","+ TotalRows, ValidRows","+ AddValidRow(), AddError()"])
    f.line([(635,560),(620,560)],"arrow",True)
    f.line([(175,400),(175,495)],dashed=True); f.text(185,454,"OgrenciId",size=12)
    f.table(660,65,340,"«interface» IStudentImportParser",["CanParse(extension): bool","Parse(stream): rows"])
    f.table(635,270,190,"CsvStudentImportParser",["CanParse, Parse"])
    f.table(835,270,190,"ExcelStudentImportParser",["CanParse, Parse"])
    f.line([(730,270),(730,218),(785,218),(785,148)],"triangle",True)
    f.line([(930,270),(930,218),(875,218),(875,148)],"triangle",True)
    f.table(635,495,390,"StudentImportService",["ImportAsync(...)","IStudentImportParser koleksiyonu"])
    f.line([(830,495),(830,440),(1010,440),(1010,168),(1000,168)],"arrow",True)
    f.save("03-siniflar.svg")


def database():
    f = Figure(1040, 650, "SQLite veritabanı diyagramı")
    f.table(25,65,390,"Kullanicilar",["PK  Id","AdSoyad, KullaniciAdi, Eposta","SifreHash, Rol, Discriminator","OgrenciNo, Bolum, Uyruk","TcKimlikNo, DogumTarihi","TelefonNo, IkametgahAdresi","TeslimYili, SaglikYardimiDurumu","OncekiStajGunSayisi","BasarisizGirisSayisi, KilitBitis"])
    f.table(610,65,400,"Ek16Belgeler",["PK  Id","OgrenciId (mantıksal ilişki)","DosyaAdi, DosyaYolu, DosyaTuru","YuklenmeTarihi, Durum","KontrolRaporu, OcrMetni","StajBaslangic, StajBitis","StajGunSayisi, StajHaftaGunleri","MuhendisSayisi, MuhendisBolumu","GoogleFormUrl, GoogleFormGonderildi","TamamlanmaTarihi"])
    f.line([(415,180),(610,180)],dashed=True)
    f.text(430,167,"1",size=14); f.text(580,167,"0..*",size=14)
    f.table(25,385,390,"GirisLoglari",["PK  Id","KullaniciAdi, Basarili","Aciklama, IpAdresi, Tarih"])
    f.text(475,410,"Kesikli çizgi uygulama ilişkisidir.",size=15)
    f.text(475,435,"SQLite şemasında fiziksel FK tanımlı değildir.",size=15)
    f.save("04-veritabani.svg")


if __name__ == "__main__":
    use_case()
    flow()
    classes()
    database()
