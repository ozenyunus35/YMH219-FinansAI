# FinansAI

**AI Destekli Akıllı Finans Yönetimi ve Harcama Analiz Sistemi**

Gelir, gider, bütçe ve birikimlerini tek yerden yönetmek isteyenler için geliştirilen, yapay zekâ destekli
Windows masaüstü uygulaması. YMH219 Nesne Tabanlı Programlama dersi dönem projesidir.

> Geliştirme sürüyor. Bu sayfa her aşamada güncellenir.

## Teknolojiler

| Katman | Kullanılan |
|---|---|
| Dil ve platform | C#, .NET 10 |
| Arayüz | Windows Forms, DevExpress WinForms |
| Veritabanı | SQLite (şifreli), Entity Framework Core 10 |
| Yapay zekâ | ML.NET, isteğe bağlı sohbet asistanı |
| Test | xUnit, GitHub Actions |

## Mimari

```
FinansAI (arayüz)  ->  FinansAI.Core (iş mantığı)  <-  FinansAI.Veri (veri erişimi)
```

- **FinansAI.Core**: varlık sınıfları, doğrulama kuralları ve servisler. Arayüzü ve veritabanını tanımaz.
- **FinansAI.Veri**: Entity Framework Core bağlamı, tablo eşlemeleri ve şifreli SQLite bağlantısı.
- **FinansAI.Testler**: birim testleri ve gerçek bir şifreli veritabanıyla çalışan testler.

## Güvenlik

- Parolalar PBKDF2-HMAC-SHA512 (210.000 yineleme) ile özetlenir, düz metin saklanmaz.
- İsteğe bağlı iki adımlı doğrulama (TOTP) ve tek seferlik kurtarma kodları.
- Art arda hatalı girişte katlanarak artan geçici kilit.
- Veritabanı dosyası bütünüyle şifrelidir; anahtar Windows DPAPI ile korunur.
- Her kullanıcı yalnızca kendi verisine erişebilir; bu kural veri katmanında zorunlu tutulur.
- Güvenlik günlüğü imzalı bir zincirdir, sonradan değiştirilirse anlaşılır.

## Derleme ve test

Gereken: .NET 10 SDK.

```bash
dotnet build YMH219-FinansAI.sln
dotnet test YMH219-FinansAI.sln
```

## Geliştiren

Yunus Emre Özen, 215542001
