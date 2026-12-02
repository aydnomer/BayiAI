using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;

namespace BayiAI.Tests;

// MasrafServisi testleri: kasadan para çıkışı, bakiye kontrolü, tarih ve kategori kuralları, gelir-gider raporu, yetki.
public class MasrafServisiTestleri
{
    private readonly SahteRepository<Masraf> _masraflar = new();
    private readonly SahteRepository<KasaBanka> _kasaBankalar = new();
    private readonly SahteRepository<Tahsilat> _tahsilatlar = new();
    private readonly SahteRepository<Bayi> _bayiler = new();
    private readonly SahteRepository<CariHareket> _cariHareketler = new();
    private readonly SahteRepository<IslemLog> _loglar = new();
    private readonly OturumBilgisi _oturum = new();
    private readonly SabitSaat _saat = new(new DateTime(2026, 12, 2, 10, 0, 0));
    private readonly MasrafServisi _servis;
    private readonly TahsilatServisi _tahsilatServisi;

    public MasrafServisiTestleri()
    {
        // Hesap 1: Merkez Kasa (nakit), hesap 2: banka.
        _kasaBankalar.Kayitlar.Add(TestYardimci.IdVer(new KasaBanka { Ad = "Merkez Kasa", Tip = KasaBankaTipi.Kasa }, 1));
        _kasaBankalar.Kayitlar.Add(TestYardimci.IdVer(new KasaBanka { Ad = "Ziraat", Tip = KasaBankaTipi.Banka }, 2));
        _bayiler.Kayitlar.Add(TestYardimci.IdVer(new Bayi { BayiKodu = "BAY001", Unvan = "Ak Ticaret", VergiNo = "1111111111", BolgeId = 1 }, 1));

        // Kasada 1000 TL nakit var (bayiden tahsilat).
        _tahsilatlar.Kayitlar.Add(TestYardimci.IdVer(new Tahsilat
        {
            BayiId = 1, KasaBankaId = 1, Tutar = 1000, OdemeTipi = OdemeTipi.Nakit, Tarih = new DateTime(2026, 12, 1, 9, 0, 0)
        }, 1));

        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Muhasebe", KullaniciAdi = "muhasebe", Rol = KullaniciRolu.Muhasebe }, 1),
                       _saat.GetUtcNow().DateTime);

        var log = new IslemLogServisi(_loglar, _oturum, _saat);
        _servis = new MasrafServisi(_masraflar, _kasaBankalar, _tahsilatlar, log, _oturum, _saat);
        _tahsilatServisi = new TahsilatServisi(_tahsilatlar, _bayiler, _kasaBankalar, _cariHareketler, log, _oturum, _saat, _masraflar);
    }

    private DateTime Bugun => _saat.GetUtcNow().DateTime.Date;

    [Fact]
    public async Task Masraf_KasaBakiyesindenDuser()
    {
        var sonuc = await _servis.EkleAsync(1, Bugun, "Kira", 300, "Aralık kirası");

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var bakiyeler = await _tahsilatServisi.KasaBakiyeleriAsync();
        var kasa = bakiyeler.Veri!.Single(x => x.Id == 1);
        Assert.Equal(1000m, kasa.Giris);
        Assert.Equal(300m, kasa.Cikis);
        Assert.Equal(700m, kasa.Bakiye);
        Assert.Equal(2, kasa.IslemSayisi);
        Assert.Single(_loglar.Kayitlar);
    }

    [Fact]
    public async Task KasadakiParadanFazlaMasraf_Reddedilir()
    {
        var sonuc = await _servis.EkleAsync(1, Bugun, "Maaş", 1500);

        Assert.False(sonuc.Basarili);
        Assert.Contains("yetersiz", sonuc.Mesaj);
        Assert.Empty(_masraflar.Kayitlar);
    }

    [Fact]
    public async Task BankaHesabi_EksiBakiyeyeDusebilir()
    {
        var sonuc = await _servis.EkleAsync(2, Bugun, "Vergi / SGK", 400);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var bakiyeler = await _tahsilatServisi.KasaBakiyeleriAsync();
        Assert.Equal(-400m, bakiyeler.Veri!.Single(x => x.Id == 2).Bakiye);
    }

    [Fact]
    public async Task IleriTarihliMasraf_Reddedilir()
    {
        var sonuc = await _servis.EkleAsync(1, Bugun.AddDays(1), "Kira", 100);

        Assert.False(sonuc.Basarili);
        Assert.Contains("İleri tarihli", sonuc.Mesaj);
    }

    [Theory]
    [InlineData("", 100)]     // kategori boş
    [InlineData("Kira", 0)]   // tutar sıfır
    [InlineData("Kira", -5)]  // tutar eksi
    public async Task EksikVeyaHataliBilgi_Reddedilir(string kategori, int tutar)
    {
        var sonuc = await _servis.EkleAsync(1, Bugun, kategori, tutar);

        Assert.False(sonuc.Basarili);
        Assert.Empty(_masraflar.Kayitlar);
    }

    [Fact]
    public async Task OlmayanHesap_Reddedilir()
    {
        var sonuc = await _servis.EkleAsync(99, Bugun, "Kira", 100);

        Assert.False(sonuc.Basarili);
        Assert.Contains("Kasa", sonuc.Mesaj);
    }

    [Fact]
    public async Task MasrafSilinince_ParaHesabaGeriDoner()
    {
        var masraf = await _servis.EkleAsync(1, Bugun, "Yakıt", 250);
        var sil = await _servis.SilAsync(masraf.Veri!.Id);

        Assert.True(sil.Basarili, sil.Mesaj);
        var bakiyeler = await _tahsilatServisi.KasaBakiyeleriAsync();
        Assert.Equal(1000m, bakiyeler.Veri!.Single(x => x.Id == 1).Bakiye);
        var liste = await _servis.ListeleAsync(Bugun.AddDays(-7), Bugun);
        Assert.Empty(liste.Veri!);
    }

    [Fact]
    public async Task KasaHareketlerinde_MasrafEksiTutarlaGorunur()
    {
        await _servis.EkleAsync(1, Bugun, "Kira", 300);

        var hareketler = await _tahsilatServisi.KasaHareketleriAsync(1);

        Assert.Equal(2, hareketler.Veri!.Count);
        var ilk = hareketler.Veri[0];                       // Masraf bugün, tahsilat dün: masraf üstte
        Assert.Equal(-300m, ilk.Tutar);
        Assert.Equal("Masraf: Kira", ilk.OdemeTipi);
    }

    [Fact]
    public async Task GelirGiderRaporu_TahsilatVeMasraflariToplar()
    {
        _tahsilatlar.Kayitlar.Add(TestYardimci.IdVer(new Tahsilat
        {
            BayiId = 1, KasaBankaId = 2, Tutar = 500, OdemeTipi = OdemeTipi.Havale, Tarih = Bugun.AddHours(9)
        }, 2));
        await _servis.EkleAsync(1, Bugun, "Kira", 300);
        await _servis.EkleAsync(1, Bugun, "Yakıt", 200);

        var sonuc = await _servis.GelirGiderAsync(Bugun.AddDays(-30), Bugun);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var r = sonuc.Veri!;
        Assert.Equal(1500m, r.Gelir);
        Assert.Equal(500m, r.Gider);
        Assert.Equal(1000m, r.Net);
        Assert.Equal(4, r.Satirlar.Count);                  // Nakit, Havale, Kira, Yakıt
        Assert.Equal(-300m, r.Satirlar.Single(x => x.Kalem == "Kira").Tutar);
    }

    [Fact]
    public async Task SatisPersoneli_MasrafGiremez()
    {
        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Satış", KullaniciAdi = "satis", Rol = KullaniciRolu.Satis }, 2),
                       _saat.GetUtcNow().DateTime);

        var sonuc = await _servis.EkleAsync(1, Bugun, "Kira", 100);

        Assert.False(sonuc.Basarili);
        Assert.Contains("yetkiniz yok", sonuc.Mesaj);
    }
}
