"""Test the supplied Ek-16 layout against a disposable local application."""
import sys
import tempfile
import time
import re
from pathlib import Path
from xml.dom import minidom
from zipfile import ZipFile
import smoke_test as s

W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main"
R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships"
PR = "http://schemas.openxmlformats.org/package/2006/relationships"
A = "http://schemas.openxmlformats.org/drawingml/2006/main"


def make_fixture(source, target, wrong=False, mark=False):
    values = {
        0: {(0,1): "10000000146", (0,3): "Yazilim Muhendisligi", (1,1): "Deneme Ogrenci Bir",
            (1,3): "0", (2,1): "01.01.2004", (2,3): "2026-2027 Bahar", (3,1): "TEST001",
            (3,3): "deneme1@example.com / +90 555 000 00 01", (4,1): "Deneme Mah Cadde No 1 Daire 1 Izmit/Kocaeli"},
        1: {(0,1): "Deneme Teknoloji", (0,3): "H", (1,1): "Yazilim", (1,3): "08.02.2027",
            (2,1): "+90 555 444 55 66", (2,3): "12.02.2027", (3,3): "5",
            (4,1): "employer@example.org", (6,1): "5", (7,1): "Deneme Mah Cadde No 2 Daire 1 Izmit/Kocaeli"},
        2: {(0,1): "Deneme Muhendis", (1,1): "Muhendis", (2,1): "employer@example.org", (3,1): "+90 555 444 55 66"}
    }
    if wrong:
        values[0][(1,1)] = "Baska Kisi"
    with ZipFile(source) as zin, ZipFile(target, "w") as zout:
        header = minidom.parseString(zin.read("word/header1.xml"))
        rels = minidom.parseString(zin.read("word/_rels/header1.xml.rels"))
        drawing = header.getElementsByTagNameNS(W, "drawing")[0]
        embed = drawing.getElementsByTagNameNS(A, "blip")[0].getAttributeNS(R, "embed")
        image_target = next(r.getAttribute("Target") for r in rels.getElementsByTagNameNS(PR, "Relationship")
                            if r.getAttribute("Id") == embed)
        for entry in zin.infolist():
            data = zin.read(entry.filename)
            if entry.filename == "word/document.xml":
                doc = minidom.parseString(data)
                body = doc.getElementsByTagNameNS(W, "body")[0]
                tables = [n for n in body.childNodes if n.nodeType == n.ELEMENT_NODE and n.localName == "tbl"]
                for ti, fields in values.items():
                    rows = [n for n in tables[ti].childNodes if n.nodeType == n.ELEMENT_NODE and n.localName == "tr"]
                    for (ri, ci), value in fields.items():
                        cells = [n for n in rows[ri].childNodes if n.nodeType == n.ELEMENT_NODE and n.localName == "tc"]
                        p = cells[ci].getElementsByTagNameNS(W, "p")[0]
                        run = doc.createElementNS(W, "w:r")
                        text = doc.createElementNS(W, "w:t")
                        text.appendChild(doc.createTextNode(value))
                        run.appendChild(text)
                        p.appendChild(run)
                if mark:
                    # Existing header image serves only as a synthetic visual marker.
                    rows = [n for n in tables[2].childNodes if n.nodeType == n.ELEMENT_NODE and n.localName == "tr"]
                    cells = [n for n in rows[0].childNodes if n.nodeType == n.ELEMENT_NODE and n.localName == "tc"]
                    p = cells[2].getElementsByTagNameNS(W, "p")[0]
                    run = doc.createElementNS(W, "w:r")
                    image = doc.importNode(drawing, True)
                    for i in range(header.documentElement.attributes.length):
                        attr = header.documentElement.attributes.item(i)
                        if attr.name.startswith("xmlns:"):
                            image.setAttribute(attr.name, attr.value)
                    image.getElementsByTagNameNS(A, "blip")[0].setAttributeNS(R, "r:embed", "rIdTestImage")
                    run.appendChild(image)
                    p.appendChild(run)
                data = doc.toxml(encoding="utf-8")
            if entry.filename == "word/_rels/document.xml.rels" and mark:
                doc = minidom.parseString(data)
                rel = doc.createElementNS(PR, "Relationship")
                for key, value in {"Id": "rIdTestImage", "Type": R + "/image", "Target": image_target}.items():
                    rel.setAttribute(key, value)
                doc.documentElement.appendChild(rel)
                data = doc.toxml(encoding="utf-8")
            zout.writestr(entry, data)


def main():
    if len(sys.argv) != 2:
        raise SystemExit("Usage: python scripts/test_ek16_docx.py path-to-blank-ek16.docx")
    admin = s.client()
    s.login(admin, "admin", s.PASSWORD)
    _, page = s.request(admin, "/Yonetici/Index")
    csv = Path(__file__).resolve().parent.parent / "ornekler" / "ogrenci-ornek.csv"
    _, page = s.multipart(admin, "/Yonetici/Import", {"__RequestVerificationToken": s.token(page)}, "file", csv.name, csv.read_bytes())
    password = re.search(r"<td>TEST001</td>\s*<td>denemeogrenci1</td>\s*<td><code>([^<]+)</code>", page).group(1)
    student = s.client()
    s.login(student, "denemeogrenci1", password)
    with tempfile.TemporaryDirectory() as tmp:
        for name, wrong, mark, expected in [
            ("wrong.docx", True, True, "Hatalı/Eksik"),
            ("unsigned.docx", False, False, "Hatalı/Eksik"),
            ("filled.docx", False, True, "Otomatik metin kontrolleri başarılı"),
        ]:
            path = Path(tmp) / name
            make_fixture(Path(sys.argv[1]), path, wrong, mark)
            _, page = s.request(student, "/Ogrenci/Ek16Yukle")
            status, _ = s.multipart(student, "/Ogrenci/Ek16Yukle",
                {"__RequestVerificationToken": s.token(page), "gunler": [1,2,3,4,5]}, "dosya", name, path.read_bytes())
            assert status == 302
            for _ in range(40):
                _, page = s.request(student, "/Ogrenci/Ek16Yukle")
                if expected in page:
                    break
                time.sleep(1)
            else:
                raise AssertionError("Unexpected result: " + name)
            print("PASS", name)


if __name__ == "__main__":
    main()
