<img src="src/FinansAI/Gorseller/amblem.png" width="92" align="right" alt="FinansAI amblemi">

# FinansAI

**AI Destekli Akıllı Finans Yönetimi ve Harcama Analiz Sistemi**

Gelirini, giderini, bütçeni ve birikimini tek yerden yöneten Windows masaüstü uygulaması. Banka ekstreni okur,
harcamaları kendiliğinden kategorilere ayırır, ay sonunu tahmin eder ve alışılmadık harcamaları haber verir.
Bütün veriler bilgisayarında, şifreli durur.

Fırat Üniversitesi Yazılım Mühendisliği, YMH219 Nesne Tabanlı Programlama dönem projesi.

![Özet sayfası](belgeler/ekranlar/ozet.png)

## Neler yapar?

| Bölüm | İçinde |
|---|---|
| **Özet** | Net varlık, ayın geliri ve gideri, ay sonu tahmini, finans sağlığı puanı, ilgilenilmesi gerekenler |
| **Hareketler** | Gelir, gider ve transferler; banka, kart ve nakit hesaplar; Excel ve CSV ekstre yükleme; fiş fotoğrafından kayıt; silineni geri alma |
| **Planlama** | Kategori bütçeleri, birikim hedefleri, düzenli ödemeler, taksitli borç ve alacaklar, ay takvimi, nakit akışı |
| **Raporlar** | Aylık rapor, yıllık rapor ve hesap özeti; PDF ve Excel çıktısı |
| **Asistan** | "Bu ay neden çok harcadım?" gibi soruları kayıtlarına bakarak yanıtlar |
| **Ayarlar** | İki adımlı giriş, otomatik kilit, güvenlik günlüğü, kategoriler, döviz kurları, şifreli yedek |

| | |
|---|---|
| ![Giriş](belgeler/ekranlar/giris.png) | ![İşlemler](belgeler/ekranlar/islemler.png) |
| ![Ekstre yükleme](belgeler/ekranlar/ekstre.png) | ![Bütçe](belgeler/ekranlar/butce.png) |
| ![Takvim](belgeler/ekranlar/takvim.png) | ![Nakit akışı](belgeler/ekranlar/nakit-akisi.png) |
| ![Asistan](belgeler/ekranlar/asistan.png) | ![Açık tema](belgeler/ekranlar/ozet-acik.png) |

## Yapay zekâ nerede?

- **Kategori tahmini:** ML.NET ile bilgisayarda eğitilen metin sınıflandırma modeli. Kullanıcı bir kategoriyi düzelttikçe
  onun seçimlerinden öğrenir. Emin değilse tahmin yazmaz, sorar.
- **Nakit akışı:** maaş, fatura ve kira gibi her ay tekrarlayanları kayıtlardan bulur, paranın hangi gün azalacağını hesaplar.
  "Bunu alırsam ne olur?" diye bir harcama denenebilir.
- **Ay sonu tahmini:** geçmiş ayların aynı dönemine bakarak kalan günlerde ne kadar harcanacağını hesaplar.
- **Uyarılar:** alışılmışın çok üstündeki harcama, iki kez çekilmiş olabilecek ödeme, zamlanan abonelik. Görülen uyarı kapatılabilir.
- **Fiş okuma:** fişin fotoğrafından iş yerini, tarihi ve tutarı bulup formu doldurur. Yazıyı Windows'un kendi tanıma bileşeni okur;
  internet gerekmez, fotoğraf bilgisayardan çıkmaz.
- **Asistan:** internetsiz çalışan yerel motorla yanıt verir. İstenirse kullanıcının kendi anahtarıyla Claude da kullanılabilir;
  izin verilmeden hiçbir veri dışarı gönderilmez.

## Teknolojiler

| Katman | Kullanılan |
|---|---|
| Dil ve platform | C#, .NET 10 |
| Arayüz | Windows Forms, DevExpress WinForms 26.2 (tablo, düzenleyiciler, grafik, rapor) |
| Veritabanı | SQLite (şifreli), Entity Framework Core 10 |
| Yapay zekâ | ML.NET, Windows yazı tanıma (OCR), Anthropic C# SDK (isteğe bağlı) |
| Test | xUnit, gerçek pencereleri açan arayüz testleri, GitHub Actions |
| Kurulum | Inno Setup |

## Mimari

```
FinansAI (arayüz)
   ├─ FinansAI.YapayZeka (tahmin, uyarı, asistan)
   │      └─ FinansAI.Core (varlıklar, kurallar, servisler)
   └─ FinansAI.Veri (EF Core, şifreleme, yedek, kurlar)
          └─ FinansAI.Core
```

`FinansAI.Core` arayüzü ve veritabanını tanımaz; onlarla yalnızca arayüzler (interface) üzerinden konuşur.
Diyagramlar `belgeler/uml` klasöründedir.

### Nesne tabanlı programlama kavramları

| Kavram | Örnek |
|---|---|
| Kapsülleme | `Hesap.BakiyeyiDenetle`: bakiye kuralı sınıfın içindedir, alanlar dışarıdan değiştirilemez |
| Kalıtım | `TemelVarlik` → `KullaniciyaAitVarlik` → `Hesap` → `KrediKarti` |
| Çok biçimlilik | `Hesap.EnDusukBakiye`, `Islem.HesapEtkisi`, `UyariKurali.Bul`; fişi Windows'ta ve Mac'te farklı sınıfların okuduğu `IYaziTanima` |
| Soyut sınıf | `EkstreOkuyucu` (şablon metot), `KayitFormu`, `Modul` |
| Arayüz (interface) | `IDepo<T>`, `ICalismaBirimi`, `IKategoriTahminci`, `IAsistan` |
| Generic ve koleksiyonlar | `IDepo<T>`, `SecimDugmesi<T>` |
| Tasarım deseni | `GeriAlma` (Memento): silinen kayıt, kendini geri kuracak bilgiyi bırakır |
| Hata yönetimi | `FinansHatasi` ve alt sınıfları, `Guvenli.Calistir` |

## Güvenlik

- Parolalar PBKDF2-HMAC-SHA512 (210.000 yineleme) ile özetlenir, düz metin saklanmaz.
- İsteğe bağlı iki adımlı doğrulama (TOTP) ve tek seferlik kurtarma kodları.
- Art arda hatalı girişte katlanarak artan geçici kilit, boşta kalınca otomatik kilit.
- Veritabanı dosyası bütünüyle şifrelidir (ChaCha20); anahtar Windows DPAPI ile korunur. Yedekler AES-256-GCM ile şifrelenir.
- Her kullanıcı yalnızca kendi verisine erişebilir; bu kural veri katmanında zorunlu tutulur.
- Güvenlik günlüğü imzalı bir zincirdir, sonradan değiştirilirse anlaşılır.
- Depoda parola, API anahtarı ya da bağlantı cümlesi yoktur.

## Derleme ve test

Gereken: Windows 10 ya da 11, .NET 10 SDK, DevExpress WinForms lisansı ya da deneme sürümü.

```bash
dotnet run --project src/FinansAI
dotnet test tests/FinansAI.Testler
```

DevExpress anahtarı kişiye özeldir ve depoda yer almaz. Uygulamayı denemek için giriş ekranındaki
**Örnek hesapla gez** düğmesi yeterlidir; uydurma verilerle dolu bir hesap açar.

Arayüz testi yalnızca doğruluğa değil hıza da bakar. Sayfa geçişi, kaydırma, boyutlandırma ve tema değişimi süreleri
`hiz.txt` dosyasına yazılır ve sınırı aşan ölçüm testi düşürür. GitHub'daki Windows makinesinde sayfa geçişi ortalama 13 ms sürer.
Sayfalar arkada hazırlanır ve son görüntüleri sıkıştırılmış olarak saklanır; açılan sayfa parça parça dolmaz, tek karede gelir.
Testler saklanan görüntüyü sayfanın gerçeğiyle nokta nokta karşılaştırır.
Veri tarafında 20.000 işlemli bir veritabanıyla doğruluk ve süre ayrıca denenir.

### Mac'te açmak

Program bir Windows uygulamasıdır; Mac'te de Windows kurmadan, açık kaynak Wine uyumluluk katmanıyla açılır.
`kurulum/mac-paketle.sh` aynı derlemeden çift tıklanan bir `FinansAI.app` hazırlar:

```bash
kurulum/mac-paketle.sh wine-stable-11.0_1-macos-x64.tar.xz ~/Applications
```

Fiş okumayı orada Windows yerine macOS'un kendi yazı tanıması yapar, dosya seçerken de macOS'un kendi penceresi açılır.
`kurulum/mac-ekran.m` her karede ekrana yalnızca değişen parçayı verir, renk dönüşümünü işlemciden ekran kartına aktarır ve
başlık çubuğunu programın rengine boyar. Arayüz testleri iki sistemde de çalıştırılır.

## Açık kaynak bileşenler

Inter ve Inter Tight yazı tipleri (SIL OFL 1.1), Lucide simgeleri (ISC), SQLite3 Multiple Ciphers (MIT), ML.NET (MIT).
Mac paketi ayrıca Wine (LGPL 2.1) içerir.

## Geliştiren

Yunus Emre Özen, 215542001
