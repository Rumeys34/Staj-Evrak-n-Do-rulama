"""Run against a disposable local instance with STAJ_ADMIN_PASSWORD set."""
import html
import http.cookiejar
import datetime
import os
from pathlib import Path
import re
import secrets
import time
import urllib.error
import urllib.parse
import urllib.request

BASE = os.environ.get("STAJ_TEST_URL", "http://127.0.0.1:5187")
PASSWORD = os.environ["STAJ_ADMIN_PASSWORD"]


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


def client():
    return urllib.request.build_opener(
        urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()), NoRedirect()
    )


def request(opener, path, data=None, content_type=None):
    headers = {"Content-Type": content_type} if content_type else {}
    req = urllib.request.Request(BASE + path, data=data, headers=headers)
    try:
        response = opener.open(req, timeout=60)
    except urllib.error.HTTPError as error:
        response = error
    with response:
        return response.status, html.unescape(response.read().decode("utf-8", "replace"))


def token(page):
    match = re.search(r'name="__RequestVerificationToken"[^>]*value="([^"]+)"', page)
    assert match, "CSRF token missing"
    return html.unescape(match.group(1))


def post_form(opener, path, fields):
    return request(opener, path, urllib.parse.urlencode(fields).encode(),
                   "application/x-www-form-urlencoded")


def multipart(opener, path, fields, file_field, filename, content):
    boundary = "test" + secrets.token_hex(12)
    parts = []
    for key, value in fields.items():
        for item in value if isinstance(value, list) else [value]:
            parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="{key}"\r\n\r\n{item}\r\n'.encode())
    parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="{file_field}"; filename="{filename}"\r\nContent-Type: application/octet-stream\r\n\r\n'.encode())
    parts.extend([content, f"\r\n--{boundary}--\r\n".encode()])
    return request(opener, path, b"".join(parts), "multipart/form-data; boundary=" + boundary)


def login(opener, username, password):
    status, page = request(opener, "/Giris/Index")
    assert status == 200, status
    status, _ = post_form(opener, "/Giris/Index", {
        "__RequestVerificationToken": token(page), "KullaniciAdi": username, "Sifre": password
    })
    assert status == 302, ("login", status)


def text_pdf(lines):
    commands = ["BT /F1 12 Tf 16 TL 50 780 Td"]
    for line in lines:
        safe = line.replace("\\", "\\\\").replace("(", "\\(").replace(")", "\\)")
        commands.append(f"({safe}) Tj T*")
    commands.append("ET")
    stream = "\n".join(commands).encode("ascii")
    objects = [
        b"<< /Type /Catalog /Pages 2 0 R >>",
        b"<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
        b"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
        b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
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
    return bytes(data)


def main():
    anonymous = client()
    assert request(anonymous, "/Yonetici/Index")[0] == 302
    assert request(anonymous, "/Giris/Cikis")[0] in (404, 405)
    admin = client()
    login(admin, "admin", PASSWORD)
    status, page = request(admin, "/Yonetici/Index")
    assert status == 200, status
    sample = Path(__file__).resolve().parent.parent / "ornekler" / "ogrenci-ornek.csv"
    status, sample_page = multipart(admin, "/Yonetici/Import", {
        "__RequestVerificationToken": token(page)
    }, "file", sample.name, sample.read_bytes())
    assert status == 200 and "Geçerli satır: 3" in re.sub(r"\s+", " ", sample_page), (
        "Sample CSV failed: " + " ".join(re.findall(r"<li>(Satır[^<]+)</li>", sample_page))
    )
    sample_password = re.search(
        r"<td>TEST001</td>\s*<td>denemeogrenci1</td>\s*<td><code>([^<]+)</code>", sample_page
    )
    if sample_password:
        sample_student = client()
        login(sample_student, "denemeogrenci1", sample_password.group(1))
        _, upload_page = request(sample_student, "/Ogrenci/Ek16Yukle")
        sample_pdf = sample.with_name("ek16-deneme.pdf")
        status, _ = multipart(sample_student, "/Ogrenci/Ek16Yukle", {
            "__RequestVerificationToken": token(upload_page), "gunler": [1, 2, 3, 4, 5]
        }, "dosya", sample_pdf.name, sample_pdf.read_bytes())
        assert status == 302, ("sample upload", status)
        for _ in range(30):
            _, upload_page = request(sample_student, "/Ogrenci/Ek16Yukle")
            if "Otomatik metin kontrolleri başarılı" in upload_page:
                break
            if "Hatalı/Eksik" in upload_page:
                report = re.search(r'style="white-space: pre-line;">(.*?)</div>', upload_page, re.S)
                raise AssertionError("Sample PDF failed: " + (report.group(1).strip() if report else "missing"))
            time.sleep(1)
        else:
            raise AssertionError("Sample PDF processing timed out")
        scanned_pdf = sample.with_name("ek16-taranmis-test.pdf")
        status, _ = multipart(sample_student, "/Ogrenci/Ek16Yukle", {
            "__RequestVerificationToken": token(upload_page), "gunler": [1, 2, 3, 4, 5]
        }, "dosya", scanned_pdf.name, scanned_pdf.read_bytes())
        assert status == 302, ("scanned upload", status)
        for _ in range(60):
            _, upload_page = request(sample_student, "/Ogrenci/Ek16Yukle")
            if "Otomatik metin kontrolleri başarılı" in upload_page:
                break
            if "Hatalı/Eksik" in upload_page:
                report = re.search(r'style="white-space: pre-line;">(.*?)</div>', upload_page, re.S)
                raise AssertionError("Scanned PDF failed: " + (report.group(1).strip() if report else "missing"))
            time.sleep(1)
        else:
            raise AssertionError("Scanned PDF processing timed out")
    suffix = secrets.token_hex(4)
    first = [int(c) for c in str(100000000 + secrets.randbelow(899999999))]
    tenth = ((sum(first[::2]) * 7 - sum(first[1::2])) % 10)
    identity = "".join(map(str, first)) + str(tenth) + str((sum(first) + tenth) % 10)
    csv = ("AdSoyad,KullaniciAdi,Eposta,TcKimlikNo,OgrenciNo,Bolum,TelefonNo,"
           "IkametgahAdresi,DogumTarihi,TeslimYili,OncekiStajGunSayisi,Uyruk,SaglikYardimiDurumu\n"
           f"Test Ogrenci,test{suffix},test{suffix}@example.com,{identity},S{suffix},"
           "Yazilim,+90 555 111 22 33,Merkez Mah Cadde No 1 Daire 2 Izmit/Kocaeli,"
           "01.01.2000,2026-2027,0,TC,1\n")
    status, page = multipart(admin, "/Yonetici/Import", {
        "__RequestVerificationToken": token(page)
    }, "file", "students.csv", csv.encode())
    assert status == 200, ("import", status)
    match = re.search(r"<code>([^<]+)</code>", page)
    assert match, "Imported account password missing"
    student = client()
    login(student, "test" + suffix, html.unescape(match.group(1)))
    assert request(student, "/Ogrenci/Index")[0] == 200
    assert request(student, "/Yonetici/Index")[0] == 302
    status, page = request(student, "/Ogrenci/Ek16Yukle")
    assert status == 200
    status, _ = multipart(student, "/Ogrenci/Ek16Yukle", {
        "__RequestVerificationToken": token(page), "gunler": "1"
    }, "dosya", "broken.pdf", b"not a PDF")
    assert status == 302, ("upload", status)
    for _ in range(30):
        status, page = request(student, "/Ogrenci/Ek16Yukle")
        if "Hatalı/Eksik" in page:
            break
        time.sleep(1)
    else:
        raise AssertionError("Invalid PDF was not rejected")

    year = datetime.date.today().year
    monday = datetime.date(year + 1, 2, 8)
    monday += datetime.timedelta(days=(-monday.weekday()) % 7)
    friday = monday + datetime.timedelta(days=4)
    pdf = text_pdf([
        "AD SOYAD Test Ogrenci", f"OGRENCI NO S{suffix}", f"TC KIMLIK NO {identity}",
        f"test{suffix}@example.com", "TELEFON +90 555 111 22 33",
        "IKAMETGAH ADRESI Merkez Mah Cadde No 1 Daire 2 Izmit/Kocaeli",
        "SAGLIK YARDIM STATUSU 1", f"{monday.year - 1}-{monday.year} Bahar",
        "STAJ BASLANGIC TARIHI " + monday.strftime("%d.%m.%Y"),
        "STAJ BITIS TARIHI " + friday.strftime("%d.%m.%Y"),
        "STAJ GUN SAYISI 5", "MUHENDIS SAYISI 5",
        "3. Isveren bilgileri", "Isveren Ad Soyad Deneme Muhendis",
        "Isveren Unvan Muhendis", "Employer contact employer@example.org +90 555 444 55 66"
    ])
    hatali_pdf = text_pdf([
        "AD SOYAD Baska Kisi", "NOT Test Ogrenci",
        f"OGRENCI NO S{suffix}", f"TC KIMLIK NO {identity}",
        f"test{suffix}@example.com", "TELEFON +90 555 111 22 33",
        "IKAMETGAH ADRESI Merkez Mah Cadde No 1 Daire 2 Izmit/Kocaeli",
        f"{monday.year - 1}-{monday.year} Guz",
        "STAJ BASLANGIC TARIHI " + monday.strftime("%d.%m.%Y"),
        "STAJ BITIS TARIHI " + friday.strftime("%d.%m.%Y"),
        "STAJ GUN SAYISI 5", "MUHENDIS SAYISI 5",
        "3. Isveren bilgileri", "Isveren Ad Soyad Deneme Muhendis",
        "Isveren Unvan Muhendis", "Employer contact employer@example.org +90 555 444 55 66"
    ])
    status, _ = multipart(student, "/Ogrenci/Ek16Yukle", {
        "__RequestVerificationToken": token(page), "gunler": [1, 2, 3, 4, 5]
    }, "dosya", "wrong-fields.pdf", hatali_pdf)
    assert status == 302
    for _ in range(30):
        _, page = request(student, "/Ogrenci/Ek16Yukle")
        if "Hatalı/Eksik" in page:
            break
        time.sleep(1)
    else:
        raise AssertionError("Incorrect fields and semester were not rejected")
    assert "yarıyılı ile uyumlu değil" in page
    assert "Ad Soyad bulunamadı veya eşleşmiyor" in page
    status, _ = multipart(student, "/Ogrenci/Ek16Yukle", {
        "__RequestVerificationToken": token(page), "gunler": [1, 2, 3, 4, 5]
    }, "dosya", "sample.pdf", pdf)
    assert status == 302, ("valid upload", status)
    for _ in range(30):
        status, page = request(student, "/Ogrenci/Ek16Yukle")
        if "Otomatik metin kontrolleri başarılı" in page:
            break
        if "Hatalı/Eksik" in page:
            report = re.search(r'style="white-space: pre-line;">(.*?)</div>', page, re.S)
            raise AssertionError("Synthetic PDF report: " + (report.group(1).strip() if report else "missing"))
        time.sleep(1)
    else:
        raise AssertionError("Valid PDF did not pass automatic checks")

    status, page = request(student, "/Hesap/SifreDegistir")
    assert status == 200
    status, _ = post_form(student, "/Hesap/SifreDegistir", {
        "__RequestVerificationToken": token(page), "MevcutSifre": html.unescape(match.group(1)),
        "YeniSifre": "NewTestPassword!2026", "YeniSifreTekrar": "NewTestPassword!2026"
    })
    assert status == 302, ("password change", status)
    login(student, "test" + suffix, "NewTestPassword!2026")
    print("PASS: login, roles, import, text/scanned PDF, invalid fields, password change")


if __name__ == "__main__":
    main()
