using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;

namespace BayiAI.Tests;

// TahsilatServisi testleri: cariye alacak yazılması, tutar ve kasa kontrolü, yetki.
public class TahsilatServisiTestleri
{
    private readonly SahteRepository<Tahsilat> _tahsilatlar = new();
    private readonly SahteRepository<Bayi> _bayiler = new();
    private readonly SahteRepository<KasaBanka> _kasaBankalar = new();
    private readonly SahteRepository<CariHareket> _cariHareketler = new();
    private readonly SahteRepository<IslemLog> _loglar = new();
    private readonly OturumBilgisi _oturum = new();
    private readonly SabitSaat _saat = new(new DateTime(2026, 11, 29, 10, 0, 0));
    private readonly TahsilatServisi _servis;

    public TahsilatServisiTestleri()
    {
        _bayiler.Kayitlar.Add(TestYardimci.IdVer(new Bayi { BayiKodu = "BAY001", Unvan = "Ak Ticaret", VergiNo = "1111111111", BolgeId = 1 }, 1));
        _kasaBankalar.Kayitlar.Add(TestYardimci.IdVer(new KasaBanka { Ad = "Merkez Kasa", Tip = KasaBankaTipi.Kasa }, 1));

        // Bayinin 1000 TL faturadan gelen borcu var.
        _cariHareketler.Kayitlar.Add(new CariHareket(1, CariIslemTipi.Fatura, borc: 1000, alacak: 0));

        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Test", KullaniciAdi = "test", Rol = KullaniciRolu.Muhasebe }, 1), _saat.GetUtcNow().DateTime);

        var log = new IslemLogServisi(_loglar, _oturum, _saat);
        _servis = new TahsilatServisi(_tahsilatlar, _bayiler, _kasaBankalar, _cariHareketler, log, _oturum, _saat);
    }

    [Fact]
    public async Task Tahsilat_CariyeAlacakYazar_VeBakiyeyiDusurur()
    {
        var sonuc = await _servis.AlAsync(bayiId: 1, kasaBankaId: 1, tutar: 400, OdemeTipi.Nakit);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Single(_tahsilatlar.Kayitlar);

        // Last: Listedeki son kayıt. Yeni eklenen cari hareket bu.
        var hareket = _cariHareketler.Kayitlar.Last();
        Assert.Equal(CariIslemTipi.Tahsilat, hareket.IslemTipi);
        Assert.Equal(400m, hareket.Alacak);
        Assert.Equal(0m, hareket.Borc);

        decimal bakiye = _cariHareketler.Kayitlar.Sum(x => x.Borc - x.Alacak);
        Assert.Equal(600m, bakiye);   // 1000 - 400 = 600 TL kaldı
    }

    [Fact]
    public async Task BorctanFazlaOdeme_KabulEdilir_BakiyeEksiyeDuser()
    {
        await _servis.AlAsync(1, 1, 1500, OdemeTipi.Havale);

        decimal bakiye = _cariHareketler.Kayitlar.Sum(x => x.Borc - x.Alacak);
        Assert.Equal(-500m, bakiye);   // Bayi 500 TL avans vermiş durumda
    }

    // Theory + InlineData: Aynı testi farklı değerlerle çalıştırır (0 ve -50 için iki ayrı test).
    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    public async Task SifirVeyaEksiTutar_Reddedilir(int tutar)
    {
        var sonuc = await _servis.AlAsync(1, 1, tutar, OdemeTipi.Nakit);

        Assert.False(sonuc.Basarili);
        Assert.Empty(_tahsilatlar.Kayitlar);
        Assert.Single(_cariHareketler.Kayitlar);   // Sadece baştaki fatura hareketi var
    }

    [Fact]
    public async Task KasaSecilmezse_Reddedilir()
    {
        var sonuc = await _servis.AlAsync(1, kasaBankaId: 99, tutar: 100, OdemeTipi.Nakit);

        Assert.False(sonuc.Basarili);
        Assert.Contains("Kasa", sonuc.Mesaj);
    }

    [Fact]
    public async Task OlmayanBayi_Reddedilir()
    {
        var sonuc = await _servis.AlAsync(bayiId: 99, kasaBankaId: 1, tutar: 100, OdemeTipi.Nakit);

        Assert.False(sonuc.Basarili);
        Assert.Contains("Bayi bulunamadı", sonuc.Mesaj);
    }

    [Fact]
    public async Task SatisPersoneli_TahsilatAlamaz()
    {
        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Satış", KullaniciAdi = "satis", Rol = KullaniciRolu.Satis }, 2), _saat.GetUtcNow().DateTime);

        var sonuc = await _servis.AlAsync(1, 1, 100, OdemeTipi.Nakit);

        Assert.False(sonuc.Basarili);
        Assert.Contains("yetkiniz yok", sonuc.Mesaj);
    }

    [Fact]
    public async Task KasaBakiyeleri_HerHesabinTahsilatlariToplanir()
    {
        _kasaBankalar.Kayitlar.Add(TestYardimci.IdVer(new KasaBanka { Ad = "Ziraat", Tip = KasaBankaTipi.Banka }, 2));
        _kasaBankalar.Kayitlar.Add(TestYardimci.IdVer(new KasaBanka { Ad = "Boş Hesap", Tip = KasaBankaTipi.Banka }, 3));
        await _servis.AlAsync(1, kasaBankaId: 1, tutar: 300, OdemeTipi.Nakit);
        await _servis.AlAsync(1, kasaBankaId: 1, tutar: 200, OdemeTipi.Nakit);
        await _servis.AlAsync(1, kasaBankaId: 2, tutar: 700, OdemeTipi.Havale);

        var sonuc = await _servis.KasaBakiyeleriAsync();

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(3, sonuc.Veri!.Count);                       // Hareketsiz hesap da listede
        var kasa = sonuc.Veri.Single(x => x.Id == 1);
        Assert.Equal(500m, kasa.Bakiye);
        Assert.Equal(2, kasa.IslemSayisi);
        Assert.Equal(500m, kasa.BugunGiris);                      // Sahte saatte "bugün" yapıldı
        Assert.Equal(700m, sonuc.Veri.Single(x => x.Id == 2).Bakiye);
        Assert.Equal(0m, sonuc.Veri.Single(x => x.Id == 3).Bakiye);
        Assert.Null(sonuc.Veri.Single(x => x.Id == 3).SonIslem);
    }

    [Fact]
    public async Task KasaHareketleri_EnYenisiUstteVeBayiAdiyla()
    {
        await _servis.AlAsync(1, kasaBankaId: 1, tutar: 300, OdemeTipi.Nakit, "ilk");
        await _servis.AlAsync(1, kasaBankaId: 1, tutar: 200, OdemeTipi.Cek, "ikinci");

        var sonuc = await _servis.KasaHareketleriAsync(1);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(2, sonuc.Veri!.Count);
        Assert.Equal("ikinci", sonuc.Veri[0].Aciklama);           // Aynı saatte: sonra kaydedilen üstte
        Assert.Equal("Ak Ticaret", sonuc.Veri[0].Bayi);
        Assert.Equal("Çek", sonuc.Veri[0].OdemeTipi);
    }

    [Fact]
    public async Task SatisPersoneli_KasaBakiyesiGoremez()
    {
        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Satış", KullaniciAdi = "satis", Rol = KullaniciRolu.Satis }, 2), _saat.GetUtcNow().DateTime);

        var sonuc = await _servis.KasaBakiyeleriAsync();

        Assert.False(sonuc.Basarili);
    }

    [Fact]
    public async Task ListeSatirlari_BayiVeHesapAdiylaGelir_TarihSuzulur()
    {
        await _servis.AlAsync(1, 1, 250, OdemeTipi.KrediKarti, "Kasım ödemesi");
        DateTime bugun = _saat.GetUtcNow().DateTime.Date;

        var bugunku = await _servis.ListeSatirlariAsync(bugun, bugun);
        var dunku = await _servis.ListeSatirlariAsync(bugun.AddDays(-1), bugun.AddDays(-1));

        var satir = Assert.Single(bugunku.Veri!);
        Assert.Equal("Ak Ticaret", satir.Bayi);
        Assert.Equal("Merkez Kasa", satir.Hesap);
        Assert.Equal("Kredi kartı", satir.OdemeTipi);
        Assert.Equal(250m, satir.Tutar);
        Assert.Empty(dunku.Veri!);
    }

    [Fact]
    public async Task Listele_BitisGunuIcindekiTahsilatDaGelir()
    {
        await _servis.AlAsync(1, 1, 100, OdemeTipi.Nakit);   // Bugün saat 10:00
        DateTime bugun = _saat.GetUtcNow().DateTime.Date;

        var sonuc = await _servis.ListeleAsync(baslangic: bugun, bitis: bugun);

        Assert.Single(sonuc.Veri!);
    }

    [Fact]
    public async Task TahsilatIptali_BorcuGeriGetirir()
    {
        var tahsilat = (await _servis.AlAsync(1, 1, 400, OdemeTipi.Nakit)).Veri!;
        _cariHareketler.Kayitlar.Last().TahsilatId = tahsilat.Id;   // Gerçekte EF doldurur

        var sonuc = await _servis.IptalEtAsync(tahsilat.Id);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Empty(await _tahsilatlar.ListeleAsync());
        Assert.Equal(1000m, (await _cariHareketler.ListeleAsync()).Sum(x => x.Borc - x.Alacak));
        Assert.False((await _servis.IptalEtAsync(tahsilat.Id)).Basarili);
    }

    [Fact]
    public async Task KasadanHarcananTahsilat_IptalEdilemez()
    {
        var masraflar = new SahteRepository<Masraf>();
        masraflar.Kayitlar.Add(new Masraf { KasaBankaId = 1, Kategori = "Kira", Tutar = 300, KullaniciId = 1 });
        var servis = new TahsilatServisi(_tahsilatlar, _bayiler, _kasaBankalar, _cariHareketler,
                                         new IslemLogServisi(_loglar, _oturum, _saat), _oturum, _saat, masraflar);
        var tahsilat = (await servis.AlAsync(1, 1, 400, OdemeTipi.Nakit)).Veri!;

        var sonuc = await servis.IptalEtAsync(tahsilat.Id);

        Assert.False(sonuc.Basarili);
        Assert.Single(await _tahsilatlar.ListeleAsync());
    }
}
