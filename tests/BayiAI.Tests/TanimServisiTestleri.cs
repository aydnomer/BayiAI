using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;

namespace BayiAI.Tests;

// TanimServisi testleri: bölge, kategori ve kasa/banka kuralları.
public class TanimServisiTestleri
{
    private readonly SahteRepository<Bolge> _bolgeler = new();
    private readonly SahteRepository<Kategori> _kategoriler = new();
    private readonly SahteRepository<KasaBanka> _kasaBankalar = new();
    private readonly SahteRepository<Bayi> _bayiler = new();
    private readonly SahteRepository<Urun> _urunler = new();
    private readonly SahteRepository<Tahsilat> _tahsilatlar = new();
    private readonly SahteRepository<IslemLog> _loglar = new();
    private readonly OturumBilgisi _oturum = new();
    private readonly SabitSaat _saat = new(new DateTime(2026, 11, 29, 10, 0, 0));
    private readonly TanimServisi _servis;

    private const string GecerliIban = "TR330006100519786457841326";

    public TanimServisiTestleri()
    {
        GirisYap(KullaniciRolu.Admin);
        var log = new IslemLogServisi(_loglar, _oturum, _saat);
        _servis = new TanimServisi(_bolgeler, _kategoriler, _kasaBankalar, _bayiler, _urunler, _tahsilatlar, log, _oturum, _saat);
    }

    private void GirisYap(KullaniciRolu rol) =>
        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Test", KullaniciAdi = "test", Rol = rol }, 1), _saat.GetUtcNow().DateTime);

    // ---------- BÖLGE ----------

    [Fact]
    public async Task BolgeEklenir_AdBosluklarindanTemizlenir()
    {
        var sonuc = await _servis.BolgeKaydetAsync(new Bolge { Ad = "  Marmara  " });

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal("Marmara", sonuc.Veri!.Ad);
        Assert.Single(_loglar.Kayitlar);
    }

    [Fact]
    public async Task AyniAdlaIkinciBolge_Eklenemez()
    {
        await _servis.BolgeKaydetAsync(new Bolge { Ad = "Ege" });

        var sonuc = await _servis.BolgeKaydetAsync(new Bolge { Ad = "Ege" });

        Assert.False(sonuc.Basarili);
        Assert.Single(_bolgeler.Kayitlar);
    }

    [Fact]
    public async Task BosAdliBolge_Eklenemez()
    {
        var sonuc = await _servis.BolgeKaydetAsync(new Bolge { Ad = "   " });

        Assert.False(sonuc.Basarili);
    }

    [Fact]
    public async Task SatisPersoneli_BolgeEkleyemez_AmaListeyiGorur()
    {
        GirisYap(KullaniciRolu.Satis);

        var ekle = await _servis.BolgeKaydetAsync(new Bolge { Ad = "Ege" });
        var liste = await _servis.BolgeListeleAsync();

        Assert.False(ekle.Basarili);    // Ayarlar yetkisi yok
        Assert.True(liste.Basarili);    // Bayi formunda bölge seçebilmeli
    }

    [Fact]
    public async Task BayisiOlanBolge_Silinemez()
    {
        var bolge = (await _servis.BolgeKaydetAsync(new Bolge { Ad = "Marmara" })).Veri!;
        _bayiler.Kayitlar.Add(new Bayi { BayiKodu = "B1", Unvan = "Ak Ticaret", VergiNo = "1111111111", BolgeId = bolge.Id });

        var sonuc = await _servis.BolgeSilAsync(bolge.Id);

        Assert.False(sonuc.Basarili);
        Assert.False(bolge.SilindiMi);
    }

    [Fact]
    public async Task BosBolge_Silinir_VeListedenCikar()
    {
        var bolge = (await _servis.BolgeKaydetAsync(new Bolge { Ad = "Marmara" })).Veri!;

        var sonuc = await _servis.BolgeSilAsync(bolge.Id);
        var liste = await _servis.BolgeListeleAsync();

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.True(bolge.SilindiMi);        // Gerçekten silinmedi, işaretlendi (soft delete)
        Assert.Empty(liste.Veri!);           // Ama listede görünmüyor
    }

    // ---------- KATEGORİ ----------

    [Fact]
    public async Task AltKategori_Eklenir()
    {
        var icecek = (await _servis.KategoriKaydetAsync(new Kategori { Ad = "İçecek" })).Veri!;

        var sonuc = await _servis.KategoriKaydetAsync(new Kategori { Ad = "Su", UstKategoriId = icecek.Id });

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
    }

    [Fact]
    public async Task AyniSeviyedeAyniAd_Olamaz_FarkliUsttenOlabilir()
    {
        var icecek = (await _servis.KategoriKaydetAsync(new Kategori { Ad = "İçecek" })).Veri!;
        var gida = (await _servis.KategoriKaydetAsync(new Kategori { Ad = "Gıda" })).Veri!;
        await _servis.KategoriKaydetAsync(new Kategori { Ad = "Diğer", UstKategoriId = icecek.Id });

        var ayniYer = await _servis.KategoriKaydetAsync(new Kategori { Ad = "Diğer", UstKategoriId = icecek.Id });
        var baskaYer = await _servis.KategoriKaydetAsync(new Kategori { Ad = "Diğer", UstKategoriId = gida.Id });

        Assert.False(ayniYer.Basarili);
        Assert.True(baskaYer.Basarili, baskaYer.Mesaj);
    }

    [Fact]
    public async Task Kategori_KendiAltininAltinaTasinamaz()
    {
        // İçecek > Su. Şimdi İçecek'in üstünü Su yapmaya çalışıyoruz: döngü olur.
        var icecek = (await _servis.KategoriKaydetAsync(new Kategori { Ad = "İçecek" })).Veri!;
        var su = (await _servis.KategoriKaydetAsync(new Kategori { Ad = "Su", UstKategoriId = icecek.Id })).Veri!;

        icecek.UstKategoriId = su.Id;
        var sonuc = await _servis.KategoriKaydetAsync(icecek);

        Assert.False(sonuc.Basarili);
        Assert.Contains("alt kategorisinin", sonuc.Mesaj);
    }

    [Fact]
    public async Task UrunuOlanKategori_Silinemez()
    {
        var su = (await _servis.KategoriKaydetAsync(new Kategori { Ad = "Su" })).Veri!;
        _urunler.Kayitlar.Add(new Urun { UrunKodu = "SU-05", Ad = "Su 5 L", ListeFiyati = 100, KategoriId = su.Id });

        var sonuc = await _servis.KategoriSilAsync(su.Id);

        Assert.False(sonuc.Basarili);
        Assert.Contains("ürün var", sonuc.Mesaj);
    }

    [Fact]
    public async Task AltKategorisiOlanKategori_Silinemez()
    {
        var icecek = (await _servis.KategoriKaydetAsync(new Kategori { Ad = "İçecek" })).Veri!;
        await _servis.KategoriKaydetAsync(new Kategori { Ad = "Su", UstKategoriId = icecek.Id });

        var sonuc = await _servis.KategoriSilAsync(icecek.Id);

        Assert.False(sonuc.Basarili);
        Assert.Contains("alt kategorileri", sonuc.Mesaj);
    }

    // ---------- KASA / BANKA ----------

    [Fact]
    public async Task BankaHesabi_IbansizEklenemez()
    {
        var sonuc = await _servis.KasaBankaKaydetAsync(new KasaBanka { Ad = "Ziraat", Tip = KasaBankaTipi.Banka });

        Assert.False(sonuc.Basarili);
        Assert.Contains("IBAN", sonuc.Mesaj);
    }

    [Fact]
    public async Task BankaHesabi_IbanBosluksuzVeBuyukHarfleSaklanir()
    {
        var sonuc = await _servis.KasaBankaKaydetAsync(new KasaBanka
        {
            Ad = "Ziraat", Tip = KasaBankaTipi.Banka, Iban = "tr33 0006 1005 1978 6457 8413 26"
        });

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(GecerliIban, sonuc.Veri!.Iban);
    }

    [Fact]
    public async Task Kasa_IbanTutmaz()
    {
        var sonuc = await _servis.KasaBankaKaydetAsync(new KasaBanka { Ad = "Merkez Kasa", Tip = KasaBankaTipi.Kasa, Iban = GecerliIban });

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Null(sonuc.Veri!.Iban);
    }

    [Fact]
    public async Task TahsilatYapilmisHesap_Silinemez()
    {
        var kasa = (await _servis.KasaBankaKaydetAsync(new KasaBanka { Ad = "Merkez Kasa", Tip = KasaBankaTipi.Kasa })).Veri!;
        _tahsilatlar.Kayitlar.Add(new Tahsilat { BayiId = 1, KasaBankaId = kasa.Id, Tutar = 100 });

        var sonuc = await _servis.KasaBankaSilAsync(kasa.Id);

        Assert.False(sonuc.Basarili);
        Assert.False(kasa.SilindiMi);
    }

    [Fact]
    public async Task MasrafOdenmisKasa_Silinemez()
    {
        var masraflar = new SahteRepository<Masraf>();
        var servis = new TanimServisi(_bolgeler, _kategoriler, _kasaBankalar, _bayiler, _urunler, _tahsilatlar,
                                      new IslemLogServisi(_loglar, _oturum, _saat), _oturum, _saat, masraflar);
        var kasa = (await servis.KasaBankaKaydetAsync(new KasaBanka { Ad = "Merkez Kasa", Tip = KasaBankaTipi.Kasa })).Veri!;
        masraflar.Kayitlar.Add(new Masraf { KasaBankaId = kasa.Id, Kategori = "Kira", Tutar = 100 });

        var sonuc = await servis.KasaBankaSilAsync(kasa.Id);

        Assert.False(sonuc.Basarili);
        Assert.Contains("masraf", sonuc.Mesaj);
        Assert.False(kasa.SilindiMi);
    }
}
