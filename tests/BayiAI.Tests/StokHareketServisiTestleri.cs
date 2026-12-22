using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;

namespace BayiAI.Tests;

// Stok hareketlerinde "kim getirdi, kim götürdü, kim kaydetti" bilgisi.
public class StokHareketServisiTestleri
{
    private readonly SahteRepository<Urun> _urunler = new();
    private readonly SahteRepository<StokHareket> _hareketler = new();
    private readonly SahteRepository<Sevkiyat> _sevkiyatlar = new();
    private readonly SahteRepository<Kullanici> _kullanicilar = new();
    private readonly OturumBilgisi _oturum = new();
    private readonly SabitSaat _saat = new(new DateTime(2026, 12, 1, 10, 0, 0));
    private readonly UrunServisi _urunServisi;
    private readonly StokHareketServisi _servis;

    public StokHareketServisiTestleri()
    {
        _urunler.Kayitlar.Add(TestYardimci.IdVer(new Urun { UrunKodu = "SU-05", Ad = "Su", ListeFiyati = 100, KategoriId = 1 }, 1));
        _urunServisi = new UrunServisi(_urunler, _hareketler,
                                       new IslemLogServisi(new SahteRepository<IslemLog>(), _oturum, _saat), _oturum, _saat);
        _servis = new StokHareketServisi(_hareketler, _sevkiyatlar, _kullanicilar, _oturum, _saat);
        GirisYap(3, "Mehmet Depo", KullaniciRolu.Depo);
    }

    private void GirisYap(int id, string ad, KullaniciRolu rol)
    {
        var k = TestYardimci.IdVer(new Kullanici { AdSoyad = ad, KullaniciAdi = ad, Rol = rol }, id);
        if (_kullanicilar.Kayitlar.All(x => x.Id != id)) _kullanicilar.Kayitlar.Add(k);
        _oturum.Baslat(k, _saat.GetUtcNow().DateTime);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task MalKabul_TeslimEdenYazilmazsa_StokGirilmez(string? teslimEden)
    {
        var sonuc = await _urunServisi.MalKabulAsync(1, 10, teslimEden, null, 60);
        Assert.False(sonuc.Basarili);
        Assert.Contains("teslim eden", sonuc.Mesaj);
        Assert.Empty(_hareketler.Kayitlar);
        Assert.Equal(0, _urunler.Kayitlar[0].StokMiktari);
    }

    [Fact]
    public async Task Hareketler_GetirenGoturenVeKaydedeniGosterir()
    {
        Assert.True((await _urunServisi.MalKabulAsync(1, 10, " Hasan Usta ", "Fatura 12", 60)).Basarili);

        _sevkiyatlar.Kayitlar.Add(TestYardimci.IdVer(new Sevkiyat { SiparisId = 1, Goturen = "Ali Şoför" }, 4));
        _hareketler.Kayitlar.Add(TestYardimci.IdVer(new StokHareket
        {
            UrunId = 1, Tarih = _saat.GetUtcNow().DateTime.AddDays(1), HareketTipi = StokHareketTipi.Cikis,
            Miktar = 3, BirimMaliyet = 60, SevkiyatId = 4, KullaniciId = 3
        }, 50));

        var depo = (await _servis.UrunHareketleriAsync(1)).Veri!;
        Assert.Equal(("Çıkış", -3, "Ali Şoför", "Mehmet Depo"), (depo[0].Islem, depo[0].Degisim, depo[0].Kisi, depo[0].Kaydeden));
        Assert.Equal(("Giriş", 10, "Hasan Usta", "Mehmet Depo"), (depo[1].Islem, depo[1].Degisim, depo[1].Kisi, depo[1].Kaydeden));
        Assert.All(depo, x => Assert.Null(x.BirimMaliyet));        // Depo maliyeti görmez

        GirisYap(1, "Yönetici", KullaniciRolu.Admin);
        Assert.Equal(60m, (await _servis.UrunHareketleriAsync(1)).Veri![1].BirimMaliyet);
    }
}
