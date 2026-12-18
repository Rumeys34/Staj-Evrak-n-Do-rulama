"""Generate a synthetic, text-based PDF for the TEST001 upload exercise."""
from datetime import date, timedelta
from pathlib import Path

today = date.today()
year = today.year + 1
start = date(year, 2, 8)
start += timedelta(days=(-start.weekday()) % 7)
end = start + timedelta(days=4)

commands = ["0.96 0.97 0.99 rg 0 770 612 72 re f",
            "0.12 0.21 0.37 rg"]


def label(x, y, size, value, font="F1"):
    value = value.replace("\\", "\\\\").replace("(", "\\(").replace(")", "\\)")
    commands.append(f"BT /{font} {size} Tf {x} {y} Td ({value}) Tj ET")


label(42, 807, 20, "EK-16 | STAJ BELGESI TESTI", "F2")
label(42, 784, 10, "TEST VERISI - Resmi belge degildir")


def section(y, title):
    commands.append(f"0.89 0.93 0.98 rg 42 {y-6} 528 20 re f")
    commands.append("0.12 0.21 0.37 rg")
    label(50, y, 12, title, "F2")


section(741, "1. Ogrenci bilgileri")
for i, value in enumerate([
    "Deneme Ogrenci Bir",
    "OGRENCI NO TEST001",
    "TC KIMLIK NO 10000000146",
    "deneme1@example.com",
    "TELEFON +90 555 000 00 01",
    "IKAMETGAH ADRESI Deneme Mah Cadde No 1 Daire 1 Izmit/Kocaeli",
    "SAGLIK YARDIM STATUSU 1",
    "Bolum: Yazilim Muhendisligi",
]):
    label(50, 710 - 22 * i, 11, value)
section(521, "2. Staj bilgileri")
for i, value in enumerate([
    f"{year-1}-{year} Bahar",
    "STAJ BASLANGIC TARIHI " + start.strftime("%d.%m.%Y"),
    "STAJ BITIS TARIHI " + end.strftime("%d.%m.%Y"),
    "STAJ GUN SAYISI 5",
]):
    label(50, 490 - 22 * i, 11, value)
section(382, "3. Isveren bilgileri")
for i, value in enumerate([
    "Firma: Deneme Teknoloji",
    "Muhendis: Deneme Muhendis",
    "MUHENDIS SAYISI 5",
    "employer@example.org",
    "TELEFON +90 555 444 55 66",
    "Imza ve kase: yonetici gorsel kontrolu icin test",
]):
    label(50, 351 - 22 * i, 11, value)
label(42, 151, 10, "Ogrenci ve staj danismani onay alanlari bos birakilmistir.")

stream = "\n".join(commands).encode("ascii")
objects = [
    b"<< /Type /Catalog /Pages 2 0 R >>",
    b"<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
    b"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 842] /Resources << /Font << /F1 4 0 R /F2 5 0 R >> >> /Contents 6 0 R >>",
    b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
    b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>",
    f"<< /Length {len(stream)} >>\nstream\n".encode() + stream + b"\nendstream",
]
data = bytearray(b"%PDF-1.4\n")
offsets = [0]
for i, obj in enumerate(objects, 1):
    offsets.append(len(data))
    data.extend(f"{i} 0 obj\n".encode() + obj + b"\nendobj\n")
xref = len(data)
data.extend(f"xref\n0 {len(offsets)}\n0000000000 65535 f \n".encode())
for offset in offsets[1:]:
    data.extend(f"{offset:010d} 00000 n \n".encode())
data.extend(f"trailer\n<< /Size {len(offsets)} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n".encode())
output = Path(__file__).resolve().parent.parent / "ornekler" / "ek16-deneme.pdf"
output.write_bytes(data)
print(output)
