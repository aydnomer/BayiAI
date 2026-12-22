using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;

namespace BayiAI.Tests;

// UrunServisi testleri: Stok sayımı.
public class UrunServisiTestleri
{
    private readonly SahteRepository<Urun> _urunler = new();
    private readonly SahteRepository<StokHareket> _hareketler = new();
    private readonly SahteRepository<IslemLog> _loglar = new();
    private readonly OturumBilgisi _oturum = new();
    private readonly SabitSaat _saat = new(new DateTime(2026, 11, 30, 10, 0, 0));
    private readonly UrunServisi _servis;
    private readonly Urun _urun;

    public UrunServisiTestleri()
    {
        // Sistemde 100 adet görünen bir ürün.
        _urun = TestYardimci.IdVer(new Urun { UrunKodu = "SU-05", Ad = "Su 5 L", ListeFiyati = 50, KategoriId = 1 }, 1);
        _urun.StokGir(100);
        _urunler.Kayitlar.Add(_urun);

        GirisYap(KullaniciRolu.Depo);
        var log = new IslemLogServisi(_loglar, _oturum, _saat);
        _servis = new UrunServisi(_urunler, _hareketler, log, _oturum, _saat);
    }

    private void GirisYap(KullaniciRolu rol) =>
        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Test", KullaniciAdi = "test", Rol = rol }, 7), _saat.GetUtcNow().DateTime);

    [Fact]
    public async Task SayimdaEksikCikarsa_StokDuser_EksiHareketYazilir()
    {
        var sonuc = await _servis.SayimAsync(_urun.Id, 97, "Kırık şişe");

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(97, _urun.StokMiktari);
        var h = Assert.Single(_hareketler.Kayitlar);
        Assert.Equal(StokHareketTipi.Sayim, h.HareketTipi);
        Assert.Equal(-3, h.Miktar);
        Assert.Equal(7, h.KullaniciId);
        Assert.Contains("Kırık şişe", h.Aciklama);
        Assert.Single(_loglar.Kayitlar);
    }

    [Fact]
    public async Task SayimdaFazlaCikarsa_StokArtar_ArtiHareketYazilir()
    {
        var sonuc = await _servis.SayimAsync(_urun.Id, 105, null);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(105, _urun.StokMiktari);
        Assert.Equal(5, Assert.Single(_hareketler.Kayitlar).Miktar);
    }

    [Fact]
    public async Task SayimTutuyorsa_HareketYazilmaz()
    {
        var sonuc = await _servis.SayimAsync(_urun.Id, 100, null);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(100, _urun.StokMiktari);
        Assert.Empty(_hareketler.Kayitlar);
    }

    [Fact]
    public async Task SifirSayilirsa_StokSifirlanir()
    {
        var sonuc = await _servis.SayimAsync(_urun.Id, 0, null);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(0, _urun.StokMiktari);
        Assert.Equal(-100, Assert.Single(_hareketler.Kayitlar).Miktar);
    }

    [Fact]
    public async Task NegatifSayim_Reddedilir()
    {
        var sonuc = await _servis.SayimAsync(_urun.Id, -1, null);

        Assert.False(sonuc.Basarili);
        Assert.Equal(100, _urun.StokMiktari);
        Assert.Empty(_hareketler.Kayitlar);
    }

    [Fact]
    public async Task SatisKullanicisi_SayimYapamaz()
    {
        GirisYap(KullaniciRolu.Satis);

        var sonuc = await _servis.SayimAsync(_urun.Id, 90, null);

        Assert.False(sonuc.Basarili);
        Assert.Equal(100, _urun.StokMiktari);
    }

    // Ürün kartı ekranda açıkken başka biri stok girişi yaptı. Kart kaydedilince güncel stok ezilmemeli.
    [Fact]
    public async Task UrunGuncelleme_StokMiktariniEzmez()
    {
        // Ekranın elindeki kopya: Aynı ürün (Id 1) ama stoğu 0 görünüyor (eski bilgi), adı değiştirilmiş.
        var ekrandaki = TestYardimci.IdVer(new Urun
        {
            UrunKodu = "su-05", Ad = "Su 5 Litre", ListeFiyati = 55, KdvOrani = 10, KategoriId = 1
        }, 1);

        var sonuc = await _servis.KaydetAsync(ekrandaki, 40);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal("Su 5 Litre", _urun.Ad);          // Kart bilgisi güncellendi
        Assert.Equal("SU-05", _urun.UrunKodu);         // Kod büyük harfe çevrildi
        Assert.Equal(55, _urun.ListeFiyati);
        Assert.Equal(100, _urun.StokMiktari);          // Stok olduğu gibi kaldı
        Assert.Single(_loglar.Kayitlar);
    }

    [Fact]
    public async Task OlmayanUrun_Sayilamaz()
    {
        var sonuc = await _servis.SayimAsync(999, 10, null);

        Assert.False(sonuc.Basarili);
    }
}
