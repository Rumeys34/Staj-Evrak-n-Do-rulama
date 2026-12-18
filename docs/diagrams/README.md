# Rapor için diyagramlar

Şekiller mevcut uygulamanın seçilmiş sınıflarını ve işleyişini gösterir. SVG dosyaları Word ve benzeri düzenleyicilere eklenebilir. Düzenlemek için `generate.py` içindeki çizimleri değiştirip `python docs/diagrams/generate.py` komutunu çalıştırın.

1. [UML kullanım senaryosu](01-kullanim-senaryosu.svg) öğrenci ve yönetici işlemlerini gösterir.
2. [İş akışı](02-is-akisi.svg) yükleme, kontroller, yönetici incelemesi, form gönderimi ve Ek-17 aşamalarını gösterir.
3. [Sınıf diyagramı](03-siniflar.svg) kalıtımı, arayüz uygulamalarını ve servis bağımlılığını gösterir. Tüm sınıflar yerine nesne yönelimli programlama örnekleri seçilmiştir.
4. [Veritabanı diyagramı](04-veritabani.svg) SQLite tablolarını ve uygulamanın öğrenci-belge ilişkisini gösterir. Mevcut şemada bu ilişki fiziksel bir yabancı anahtar kısıtıyla tanımlı değildir.

Raporun yöntem bölümünde şekilleri metin içinde açıklayın. Kapsüllemeye `StudentImportResult`, soyutlama ve çok biçimliliğe `IStudentImportParser` uygulamaları, kalıtıma `User`, `Ogrenci` ve `Yonetici` örnek verilebilir.
