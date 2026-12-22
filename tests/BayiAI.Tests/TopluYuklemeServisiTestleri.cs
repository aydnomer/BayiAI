using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;

namespace BayiAI.Tests;

// TopluYuklemeServisi testleri: Excel satırlarından bayi ve ürün ekleme, hatalı satırların raporlanması.
public class TopluYuklemeServisiTestleri
{
    private readonly SahteRepository<Bayi> _bayiler = new();
    private readonly SahteRepository<Siparis> _siparisler = new();
    private readonly SahteRepository<Urun> _urunler = new();
    private readonly SahteRepository<StokHareket> _stokHareketleri = new();
    private readonly SahteRepository<Bolge> _bolgeler = new();
    private readonly SahteRepository<Kategori> _kategoriler = new();
    private readonly SahteRepository<NumaraSerisi> _seriler = new();
    private readonly SahteRepository<IslemLog> _loglar = new();
    private readonly OturumBilgisi _oturum = new();
    private readonly SabitSaat _saat = new(new DateTime(2026, 12, 2, 10, 0, 0));
    private readonly TopluYuklemeServisi _servis;

    public TopluYuklemeServisiTestleri()
    {
        _bolgeler.Kayitlar.Add(TestYardimci.IdVer(new Bolge { Ad = "Doğu Anadolu" }, 1));
        _kategoriler.Kayitlar.Add(TestYardimci.IdVer(new Kategori { Ad = "İçecek" }, 1));
        _seriler.Kayitlar.Add(new NumaraSerisi { Kod = NumaraServisi.Bayi, Onek = "B", Yil = 2026, Uzunluk = 4 });
        GirisYap(KullaniciRolu.Admin);

        var log = new IslemLogServisi(_loglar, _oturum, _saat);
        var numara = new NumaraServisi(_seriler, _saat);
        var bayiServisi = new BayiServisi(_bayiler, _siparisler, numara, log, _oturum, _saat);
        var urunServisi = new UrunServisi(_urunler, _stokHareketleri, log, _oturum, _saat);
        _servis = new TopluYuklemeServisi(bayiServisi, urunServisi, _bolgeler, _kategoriler, _oturum, _saat);
    }

    private void GirisYap(KullaniciRolu rol) =>
        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Test", KullaniciAdi = "test", Rol = rol }, 1), _saat.GetUtcNow().DateTime);

    // Excel'deki bir satır: Başlık → değer.
    private static Dictionary<string, string> Satir(params (string Baslik, string Deger)[] hucreler) =>
        hucreler.ToDictionary(h => h.Baslik, h => h.Deger);

    [Theory]
    [InlineData("İskonto %", "iskonto")]
    [InlineData("E-posta", "eposta")]
    [InlineData("Liste Fiyatı", "listefiyati")]
    [InlineData("  Başlangıç Stoğu ", "baslangicstogu")]
    [InlineData("BÖLGE", "bolge")]
    public void Sadelestir_TurkceKarakterVeIsaretleriTemizler(string baslik, string beklenen) =>
        Assert.Equal(beklenen, TopluYuklemeServisi.Sadelestir(baslik));

    [Fact]
    public async Task Bayiler_Yuklenir_HataliSatirRaporlanir()
    {
        var satirlar = new List<Dictionary<string, string>>
        {
            Satir(("Unvan", "Yaman Gıda"), ("Vergi No", "1234567890"), ("Bölge", "doğu anadolu"), ("İskonto %", "5"), ("Risk Limiti", "50.000,00")),
            Satir(("Unvan", "Hatalı Bayi"), ("Vergi No", "1234567891"), ("Bölge", "Doğu Anadolu")),   // vergi no geçersiz
            Satir(("Unvan", ""), ("Vergi No", ""), ("Bölge", "")),                                       // boş satır
            Satir(("Unvan", "Uzak Bayi"), ("Vergi No", "9876543217"), ("Bölge", "Ege"))                  // bölge yok
        };

        var sonuc = await _servis.BayileriYukleAsync(satirlar);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(1, sonuc.Veri!.Eklenen);
        Assert.Equal(1, sonuc.Veri.Atlanan);
        Assert.Equal(2, sonuc.Veri.Hatalar.Count);
        Assert.StartsWith("Satır 3:", sonuc.Veri.Hatalar[0]);
        Assert.Contains("Ege", sonuc.Veri.Hatalar[1]);

        var bayi = Assert.Single(_bayiler.Kayitlar);
        Assert.Equal(50000m, bayi.RiskLimiti);
        Assert.Equal(5m, bayi.IskontoOrani);
        Assert.Equal(1, bayi.BolgeId);
        Assert.StartsWith("B2026", bayi.BayiKodu);             // Kod otomatik verildi
    }

    [Fact]
    public async Task Urunler_Yuklenir_BaslangicStoguGirilir()
    {
        var satirlar = new List<Dictionary<string, string>>
        {
            Satir(("Kod", "su-05"), ("Ad", "Su 5 L"), ("Kategori", "içecek"), ("Liste Fiyatı", "45,50"), ("Alış Fiyatı", "30"), ("Başlangıç Stoğu", "120")),
            Satir(("Kod", "AY-1"), ("Ad", "Ayran"), ("Kategori", "İçecek"), ("Liste Fiyatı", "abc"))   // fiyat sayı değil
        };

        var sonuc = await _servis.UrunleriYukleAsync(satirlar);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(1, sonuc.Veri!.Eklenen);
        Assert.Single(sonuc.Veri.Hatalar);
        var urun = Assert.Single(_urunler.Kayitlar);
        Assert.Equal("SU-05", urun.UrunKodu);
        Assert.Equal(45.50m, urun.ListeFiyati);
        Assert.Equal(20m, urun.KdvOrani);                      // KDV boşsa %20
        Assert.Equal(120, urun.StokMiktari);
        Assert.Single(_stokHareketleri.Kayitlar);
    }

    [Theory]
    [InlineData("45,50", 45.50)]       // Türkçe ondalık
    [InlineData("45.5", 45.5)]         // Excel'in noktalı ondalığı
    [InlineData("1.250", 1250)]        // Türkçe binlik
    [InlineData("1.250,75", 1250.75)]
    [InlineData("1250.75", 1250.75)]
    [InlineData("100 TL", 100)]
    public async Task ListeFiyati_FarkliYazimlarDogruOkunur(string yazilan, double beklenen)
    {
        var sonuc = await _servis.UrunleriYukleAsync(new()
        {
            Satir(("Kod", "X-1"), ("Ad", "Deneme"), ("Kategori", "İçecek"), ("Liste Fiyatı", yazilan), ("Alış Fiyatı", "1"))
        });

        Assert.Equal(1, sonuc.Veri!.Eklenen);
        Assert.Equal((decimal)beklenen, _urunler.Kayitlar.Single().ListeFiyati);
    }

    [Fact]
    public async Task SatisPersoneli_UrunYukleyemez()
    {
        GirisYap(KullaniciRolu.Satis);

        var sonuc = await _servis.UrunleriYukleAsync(new() { Satir(("Kod", "X"), ("Ad", "X")) });

        Assert.False(sonuc.Basarili);
    }
}
