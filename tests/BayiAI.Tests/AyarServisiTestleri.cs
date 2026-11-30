using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;

namespace BayiAI.Tests;

// AyarServisi testleri: Firma bilgileri okunur, sadece Admin değiştirir, hatalı değer kaydedilmez.
public class AyarServisiTestleri
{
    private readonly SahteRepository<FirmaAyar> _ayarlar = new();
    private readonly SahteRepository<IslemLog> _loglar = new();
    private readonly OturumBilgisi _oturum = new();
    private readonly SabitSaat _saat = new(new DateTime(2026, 11, 30, 10, 0, 0));
    private readonly AyarServisi _servis;

    public AyarServisiTestleri()
    {
        // Gerçek veritabanında migration'ın eklediği tek satırı (Id = 1) taklit ediyoruz.
        _ayarlar.Kayitlar.Add(TestYardimci.IdVer(new FirmaAyar { Unvan = "Firma Adı" }, 1));
        GirisYap(KullaniciRolu.Admin);
        var log = new IslemLogServisi(_loglar, _oturum, _saat);
        _servis = new AyarServisi(_ayarlar, log, _oturum, _saat);
    }

    private void GirisYap(KullaniciRolu rol) =>
        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Test", KullaniciAdi = "test", Rol = rol }, 1), _saat.GetUtcNow().DateTime);

    // Geçerli değerlerle dolu bir ayar nesnesi. Testler bunun bir alanını bozup dener.
    private static FirmaAyar GecerliAyar() => new()
    {
        Unvan = "  Aydın Dağıtım Ltd. Şti.  ",
        VergiNo = "1234567890",
        VergiDairesi = "Kadıköy",
        Telefon = "02161234567",
        Eposta = "info@aydindagitim.com",
        VarsayilanKdvOrani = 10,
        VarsayilanVadeGun = 45
    };

    [Fact]
    public async Task SatisKullanicisi_AyarlariOkuyabilir()
    {
        GirisYap(KullaniciRolu.Satis);

        var sonuc = await _servis.GetirAsync();

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal("Firma Adı", sonuc.Veri!.Unvan);
    }

    [Fact]
    public async Task GirisYapilmadan_AyarOkunamaz()
    {
        _oturum.Kapat();

        var sonuc = await _servis.GetirAsync();

        Assert.False(sonuc.Basarili);
    }

    [Fact]
    public async Task Admin_AyarlariKaydeder_YeniSatirEklenmez()
    {
        var sonuc = await _servis.KaydetAsync(GecerliAyar());

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        // Tablo tek satırlık kalmalı, değerler mevcut satıra yazılmalı.
        var ayar = Assert.Single(_ayarlar.Kayitlar);
        Assert.Equal("Aydın Dağıtım Ltd. Şti.", ayar.Unvan);
        Assert.Equal(10, ayar.VarsayilanKdvOrani);
        Assert.Equal(45, ayar.VarsayilanVadeGun);
        Assert.Single(_loglar.Kayitlar);
    }

    [Fact]
    public async Task SatisKullanicisi_AyarKaydedemez()
    {
        GirisYap(KullaniciRolu.Satis);

        var sonuc = await _servis.KaydetAsync(GecerliAyar());

        Assert.False(sonuc.Basarili);
        Assert.Equal("Firma Adı", _ayarlar.Kayitlar[0].Unvan);
    }

    [Fact]
    public async Task GecersizVergiNo_Kaydedilmez()
    {
        var yeni = GecerliAyar();
        yeni.VergiNo = "1111111111";   // Kontrol hanesi tutmayan VKN

        var sonuc = await _servis.KaydetAsync(yeni);

        Assert.False(sonuc.Basarili);
        Assert.Equal("Firma Adı", _ayarlar.Kayitlar[0].Unvan);
    }

    [Theory]
    [InlineData(18)]   // Eski KDV oranı, artık geçerli değil
    [InlineData(-1)]
    public async Task GecersizKdv_Kaydedilmez(int kdv)
    {
        var yeni = GecerliAyar();
        yeni.VarsayilanKdvOrani = kdv;

        var sonuc = await _servis.KaydetAsync(yeni);

        Assert.False(sonuc.Basarili);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(366)]
    public async Task GecersizVadeGunu_Kaydedilmez(int gun)
    {
        var yeni = GecerliAyar();
        yeni.VarsayilanVadeGun = gun;

        var sonuc = await _servis.KaydetAsync(yeni);

        Assert.False(sonuc.Basarili);
    }

    [Fact]
    public async Task BirMegabayttanBuyukLogo_Kaydedilmez()
    {
        var yeni = GecerliAyar();
        yeni.Logo = new byte[1024 * 1024 + 1];

        var sonuc = await _servis.KaydetAsync(yeni);

        Assert.False(sonuc.Basarili);
    }

    [Fact]
    public async Task BosUnvan_Kaydedilmez()
    {
        var yeni = GecerliAyar();
        yeni.Unvan = "   ";

        var sonuc = await _servis.KaydetAsync(yeni);

        Assert.False(sonuc.Basarili);
    }
}
