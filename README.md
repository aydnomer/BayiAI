# BayiAI

**Yapay Zeka Destekli Bayi Yönetim ve Ön Muhasebe Otomasyonu**

BayiAI, ürünlerini bayiler üzerinden satan üretici ve toptancı firmalar için bir masaüstü uygulamasıdır. Firma; bayilerini, bayilerden gelen siparişleri, stoğunu, faturalarını ve bayilerden olan alacağını tek bir programdan yönetir. Yapay zeka, bayinin bir sonraki siparişini tahmin eder, bayinin ödeme riskini yorumlar ve doğal dille yazılan soruları rapora çevirir.

> Nesne Tabanlı Programlama dersi dönem projesi.

![Ana sayfa](docs/ekranlar/ana-sayfa.png)

## Özellikler

- **Bayi yönetimi:** Bölge, yetkili kişi, bayiye özel iskonto oranı ve risk (kredi) limiti
- **Sipariş akışı:** Beklemede → Onaylandı → Sevk edildi → Teslim edildi. Onay bekleyen sipariş düzenlenebilir, sevk edilmeyen sipariş iptal edilebilir
- **Ürün ve stok:** Kategori ağacı, kritik stok uyarısı, her stok hareketinin kaydı; malı kimin getirdiği, kimin yola çıkardığı ve götürdüğü
- **Ön muhasebe:** Fatura, tahsilat, kasa/banka, bayi cari hesabı (borç/alacak), vadesi geçmiş alacaklar, masraflar
- **İade ve iptal:** Ürünlü iadede mal stoğa geri girer; yanlış kesilen fatura ve yanlış girilen tahsilat iptal edilebilir
- **Risk kontrolü:** Bayinin risk limitini aşan sipariş kaydedilmez ve onaylanmaz
- **Kullanıcılar ve yetkiler:** Yönetici, Satış, Depo, Muhasebe rolleri; her kullanıcı yalnızca yetkisi olan ekran ve düğmeleri görür
- **İşlem kayıtları:** Kim, ne zaman, neyi değiştirdi; eski ve yeni değerleriyle
- **Eş zamanlı kullanım:** Aynı sipariş veya ürünü iki kişi aynı anda değiştirirse ikincisi uyarılır, kayıt ezilmez
- **Raporlar:** Yazdırılabilir / PDF fatura (önizleme penceresinden), cari ekstre, satış grafikleri (DevExpress ChartControl)
- **Kâr:** stok girişinde ağırlıklı ortalama alış fiyatı, satış anındaki maliyet, ürün / bayi / ay bazında brüt kâr (iadeler düşülmüş) ve masraflar düşülünce net kâr
- Sol menü kenarından fareyle genişletilip daraltılabilir, seçilen genişlik hatırlanır
- **Yapay zeka:**
  - Sipariş tahmini: miktarları program hesaplar (son 3 ayın ağırlıklı ortalaması), yapay zeka yorumlar
  - Bayi risk yorumu: risk seviyesini program belirler (limit doluluğu ve vadesi geçen borç), yapay zeka yorumlar
  - Doğal dille sorgu ("bu ay en çok borcu olan 5 bayi"); soru mikrofonla da sorulabilir
  - Genel asistan: hesaplama (iskonto, KDV, kâr), öneri, mesaj yazma ve genel sorular; firma rakamları yalnızca programdan alınır
  - Gemini'ye ulaşılamazsa bilgisayardaki yerel model (Ollama) devreye girer

## Ekran görüntüleri

| Siparişler | Cari hesaplar |
| --- | --- |
| ![Siparişler](docs/ekranlar/siparisler.png) | ![Cari hesaplar](docs/ekranlar/cari-hesaplar.png) |
| **Faturalar** | **Yapay zeka asistanı** |
| ![Faturalar](docs/ekranlar/faturalar.png) | ![Yapay zeka asistanı](docs/ekranlar/yapay-zeka.png) |

Görüntülerdeki firma, bayi ve tutarlar uydurma örnek veridir.

## Kullanılan teknolojiler

| Alan | Teknoloji |
| --- | --- |
| Dil / IDE | C#, .NET 10 (LTS), Visual Studio 2026 |
| Arayüz | Windows Forms + DevExpress 26.1 |
| Veritabanı | SQL Server LocalDB |
| Veri erişimi | Entity Framework Core 10 |
| Yapay zeka | Gemini API (HttpClient), yedek olarak yerel Ollama |
| Test | xUnit |
| Sürüm kontrolü | Git + GitHub |

## Mimari

Katmanlı yapı, her katman ayrı bir proje. Arayüz veritabanına doğrudan yazmaz; iş kuralları ve yetki kontrolü servislerdedir.

```
BayiAI.slnx
├── src/BayiAI.Core       Entity, enum, interface, exception (hiçbir projeye bağlı değil)
├── src/BayiAI.Data       DbContext, repository, migration (Core'a bağlı)
├── src/BayiAI.Business   Servisler, doğrulama, iş kuralları, yapay zeka (Core'a bağlı)
├── src/BayiAI.UI         DevExpress WinForms arayüzü
└── tests/BayiAI.Tests    İş kuralları testleri (veritabanı gerektirmez)
```

Veritabanı 19 tablodan oluşur ve EF Core migration'ları ile kurulur (`src/BayiAI.Data/Migrations`). `database/01_tablolar.sql` ilk 15 tablonun düz SQL halidir; ilişkileri okumak içindir, kurulumda çalıştırılmaz.

## Kurulum ve çalıştırma

Gerekenler: Windows, Visual Studio 2026 (.NET masaüstü geliştirme iş yükü, SQL Server LocalDB dahil) ve DevExpress 26.1 WinForms (30 günlük deneme sürümü yeterlidir).

1. Depoyu klonlayın ve `BayiAI.slnx` dosyasını Visual Studio'da açın:
   ```
   git clone https://github.com/aydnomer/BayiAI.git
   ```
2. `src/BayiAI.UI/appsettings.example.json` dosyasını aynı klasöre `appsettings.json` adıyla kopyalayın. `ApiAnahtari` alanına kendi Gemini anahtarınızı yazın (Google AI Studio'dan alınır). Anahtar olmadan da yapay zeka dışındaki her şey çalışır.
3. `BayiAI.UI` projesini başlangıç projesi yapıp çalıştırın. Veritabanı ilk açılışta kendiliğinden kurulur, sonraki sürümlerdeki değişiklikler de açılışta uygulanır.

### Masaüstüne kurma

Programı Visual Studio olmadan, masaüstü kısayolundan açmak için depo klasöründe:

```
powershell -ExecutionPolicy Bypass -File masaustune-kur.ps1
```

Kod değiştikten sonra aynı komut kurulu programı günceller. Kurulu klasörde `appsettings.json` (API anahtarı) bulunur, bu klasörü kimseyle paylaşmayın.

### İlk giriş

İlk açılışta `admin` kullanıcısı oluşturulur. Geçici şifre `Bayi2026`; ilk girişte yeni şifre belirlemeniz istenir.

### Örnek veri (isteğe bağlı)

Boş veritabanına, programı ilk kez çalıştırmadan önce yüklenir. Package Manager Console'da tabloları kurun, sonra `database/02_ornek_veri.sql` dosyasını çalıştırın:

```
Update-Database -Project BayiAI.Data -StartupProject BayiAI.Data
```

Örnek kullanıcılar `admin`, `ayse` (Satış), `mehmet` (Depo) ve `zeynep` (Muhasebe) olur; geçici şifreleri aynıdır.

### Yerel yapay zeka (isteğe bağlı)

İnternet veya Gemini kotası yokken de cevap alabilmek için [Ollama](https://ollama.com) kurup modeli indirin:

```
ollama pull qwen2.5:3b
```

Yalnızca yerel modeli kullanmak için `appsettings.json` içinde `Saglayici` değerini `Ollama` yapın. Yerel model bilgisayarda çalışır, veriler dışarı gönderilmez; cevap kalitesi Gemini'den düşüktür ve sesli soruyu desteklemez.

### Testler

```
dotnet test tests/BayiAI.Tests
```

362 test; sipariş, risk limiti, stok, fatura, tahsilat, iade, yetki, giriş güvenliği ve yapay zeka hesaplarını kapsar.

> `appsettings.json` dosyası `.gitignore` içindedir. Bağlantı dizesi ve API anahtarı depoya yüklenmez.

## Lisans

MIT
