# Staj Evrak Doğrulama Sistemi

ASP.NET Core MVC, SQLite ve Entity Framework Core ile geliştirilen Ek-16 başvuru uygulaması.

## Yerel kurulum

1. .NET 10 SDK kurulu olmalıdır.
2. PowerShell ile proje klasöründe aşağıdaki komutları çalıştırın.

```powershell
dotnet restore
$password = Read-Host "İlk yönetici şifresi (en az 12 karakter)" -AsSecureString
$env:STAJ_ADMIN_PASSWORD = [System.Net.NetworkCredential]::new("", $password).Password
dotnet run
```

Terminalde gösterilen adresi açın. İlk çalıştırmada veritabanı ve `admin` hesabı oluşturulur. Şifre yalnızca ilk hesap oluşturulurken kullanılır. Sonraki çalıştırmalarda mevcut hesap korunur. Şifreyi kaynak koda yazmayın.

Yönetici panelinden CSV veya XLSX öğrenci listesi yüklenebilir. Yeni hesapların geçici şifreleri aktarım sonucunda gösterilir. Öğrenciler girişten sonra menüden şifrelerini değiştirebilir.

## Belge işleme

- PDF, DOCX ve görüntüler desteklenir. Taranmış PDF ve görüntüler için Türkçe ve İngilizce Tesseract verileri projeye dahildir.
- Eski DOC dosyaları için LibreOffice gerekir. `soffice` PATH üzerinde değilse `STAJ_SOFFICE` ortam değişkenine çalıştırılabilir dosyanın tam yolunu verin.
- Belge kontrolü arka planda yapılır. Öğrenci sonuç sayfasını yenileyerek durumu görebilir. İmza ve kaşe için şablona göre isteğe bağlı boş alan kontrolü ve yönetici incelemesi bulunur. [Şablon ayarları](docs/gorsel-kontrol.md)
- Google Form bağlantısı herkese açık olmalıdır. Form alanlarının başlıkları uygulamadaki eşleştirmelerle uyumlu olmalıdır. Gerçek veri göndermeden önce kendi test formunuzla doğrulayın.
- Ek-17 çıktısı `Templates/Ek17.xlsx` şablonundan üretilir.

## Veriler ve güvenlik

Yeni belgeler `App_Data/belgeler` altında saklanır. SQLite veritabanı, yüklemeler ve anahtarlar Git'e eklenmemelidir. Eski sürümdeki `wwwroot/uploads` dosyaları ve veritabanı varsa önce yedekleyin. Eski kayıtların dosya yolları okunabilir, ancak bu dizindeki dosyaların web üzerinden sunulmadığından emin olun. Gerçek öğrenci verilerini paylaşmayın.

Farklı bir veritabanı için `ConnectionStrings__DefaultConnection` ortam değişkeni kullanılabilir. Üretim ortamında HTTPS, erişim izinleri ve anahtarların güvenli saklanması ayrıca yapılandırılmalıdır.

## Kontrol

```powershell
dotnet build
```

`scripts/smoke_test.py` giriş, rol ayrımı, öğrenci aktarımı ve geçersiz belge yüklemesini kontrol eder. Test kayıt oluşturur. Yalnızca ayrı bir test veritabanıyla çalıştırın. Uygulama `http://127.0.0.1:5187` adresinde çalışırken aynı yönetici şifresini içeren `STAJ_ADMIN_PASSWORD` ile `python scripts/smoke_test.py` komutunu çalıştırın. Farklı adres için `STAJ_TEST_URL` kullanılabilir.

[Rapor diyagramları](docs/diagrams/README.md) ve [teslim kontrol listesi](docs/teslim-kontrol.md) ayrıca hazırlanmıştır.

Ek-16 Word tablo düzenini sınamak için ayrı test veritabanında çalışan uygulamaya karşı `python scripts/test_ek16_docx.py <boş-ek16.docx>` komutunu kullanın. Test, örnek öğrenci hesapları ve kurmaca doldurulmuş kopyalar oluşturur. Gerçek imza veya kaşe doğrulaması yapmaz.
