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
}
