# Ek-16 görsel alan kontrolü

PDF ve görüntülerde imza ve kaşe alanlarına eklenen koyu işaretler, boş resmi şablonla karşılaştırılabilir. Bu yöntem işaretin gerçekliğini doğrulamaz. Yönetici görsel incelemeyi sürdürmelidir.

Desteklenen DOCX tablo düzeninde imza/kaşe hücresindeki gömülü görseller aranır. Hücre boşsa belge reddedilir. Bir görselin bulunması imza ve kaşenin ikisinin de mevcut veya geçerli olduğunu kanıtlamaz. Diğer Word düzenlerinde yönetici kontrolü gerekir.

## Şablonu yapılandırma

Resmi boş Ek-16 belgesini yerel bir PDF veya görüntü olarak saklayın. Şablon ve doldurulmuş belge aynı sayfa düzeninde, benzer ölçekte ve hizalı olmalıdır. Örnek yapılandırma aşağıdadır. Koordinatlar örnektir ve resmi şablon üzerinde ölçülmelidir.

```json
{
  "referans": "bos-ek16.pdf",
  "imza": { "sayfa": 0, "x": 0.12, "y": 0.72, "genislik": 0.25, "yukseklik": 0.10 },
  "kase": { "sayfa": 0, "x": 0.58, "y": 0.72, "genislik": 0.25, "yukseklik": 0.10 },
  "esik": 0.015
}
```

`sayfa` sıfırdan başlar. Koordinatlar sol üst köşeye göre 0–1 aralığındadır. `referans` yolu yapılandırma dosyasının konumuna göre çözülür. PowerShell oturumunda uygulamayı başlatmadan önce `$env:STAJ_EK16_GORSEL_KALIP` değişkenine JSON dosyasının tam yolunu verin.

Boş ve doldurulmuş örneklerle eşiği sınayın. Tarama kayması, gölge, düşük çözünürlük ve farklı şablonlar yanlış sonuç üretebilir. Yapılandırma yoksa veya okunamazsa rapor görsel inceleme gerektiğini belirtir. El yazısı tanıma için mevcut Tesseract çıktısının gerçek belgelerde ayrıca doğrulanması gerekir.
