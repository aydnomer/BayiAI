using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;

namespace BayiAI.Tests;

// OzelFiyatServisi testleri: ekleme, aynı ürün için güncelleme (çift kayıt olmaz), silme, yetki.
public class OzelFiyatServisiTestleri
{
    private readonly SahteRepository<BayiOzelFiyat> _ozelFiyatlar = new();
    private readonly SahteRepository<Bayi> _bayiler = new();
    private readonly SahteRepository<Urun> _urunler = new();
    private readonly SahteRepository<IslemLog> _loglar = new();
    private readonly OturumBilgisi _oturum = new();
    private readonly SabitSaat _saat = new(new DateTime(2026, 12, 2, 10, 0, 0));
    private readonly OzelFiyatServisi _servis;

    public OzelFiyatServisiTestleri()
    {
        _bayiler.Kayitlar.Add(TestYardimci.IdVer(new Bayi { BayiKodu = "BAY001", Unvan = "Ak Ticaret", VergiNo = "1111111111", BolgeId = 1 }, 1));
        _urunler.Kayitlar.Add(TestYardimci.IdVer(new Urun { UrunKodu = "SU-05", Ad = "Su 5 L", ListeFiyati = 100, KategoriId = 1 }, 1));
        GirisYap(KullaniciRolu.Admin);

        var log = new IslemLogServisi(_loglar, _oturum, _saat);
        _servis = new OzelFiyatServisi(_ozelFiyatlar, _bayiler, _urunler, log, _oturum, _saat);
    }

    private void GirisYap(KullaniciRolu rol) =>
        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Test", KullaniciAdi = "test", Rol = rol }, 1), _saat.GetUtcNow().DateTime);

    [Fact]
    public async Task OzelFiyatEklenir_IndirimYuzdesiHesaplanir()
    {
        var sonuc = await _servis.KaydetAsync(1, 1, 85);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var liste = await _servis.ListeleAsync(1);
        var satir = Assert.Single(liste.Veri!);
        Assert.Equal(85m, satir.OzelFiyat);
        Assert.Equal(100m, satir.ListeFiyati);
        Assert.Equal(15m, satir.IndirimYuzde);
    }

    [Fact]
    public async Task AyniUrunIkinciKez_KaydedilinceGuncellenir()
    {
        await _servis.KaydetAsync(1, 1, 85);
        var sonuc = await _servis.KaydetAsync(1, 1, 80);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Single(_ozelFiyatlar.Kayitlar);
        Assert.Equal(80m, _ozelFiyatlar.Kayitlar[0].Fiyat);
    }

    [Fact]
    public async Task ListeFiyatindanYuksekFiyat_KaydedilirAmaUyarilir()
    {
        var sonuc = await _servis.KaydetAsync(1, 1, 120);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Contains("yüksek", sonuc.Mesaj);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public async Task SifirVeyaEksiFiyat_Reddedilir(int fiyat)
    {
        var sonuc = await _servis.KaydetAsync(1, 1, fiyat);

        Assert.False(sonuc.Basarili);
        Assert.Empty(_ozelFiyatlar.Kayitlar);
    }

    [Fact]
    public async Task Silinen_OzelFiyat_ListedenCikar()
    {
        var kayit = await _servis.KaydetAsync(1, 1, 85);
        await _servis.SilAsync(kayit.Veri!.Id);

        var liste = await _servis.ListeleAsync(1);
        Assert.Empty(liste.Veri!);
    }

    [Fact]
    public async Task DepoPersoneli_OzelFiyatGiremez()
    {
        GirisYap(KullaniciRolu.Depo);

        var sonuc = await _servis.KaydetAsync(1, 1, 85);

        Assert.False(sonuc.Basarili);
        Assert.Contains("yetkiniz yok", sonuc.Mesaj);
    }
}
