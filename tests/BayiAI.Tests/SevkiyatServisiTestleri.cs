using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;

namespace BayiAI.Tests;

// SevkiyatServisi testleri: stok düşüşü, stok hareketi, durum geçişleri, yetki.
public class SevkiyatServisiTestleri
{
    private readonly SahteRepository<Bayi> _bayiler = new();
    private readonly SahteSiparisRepository _siparisler;
    private readonly SahteRepository<Sevkiyat> _sevkiyatlar = new();
    private readonly SahteRepository<StokHareket> _stokHareketleri = new();
    private readonly SahteRepository<IslemLog> _loglar = new();
    private readonly OturumBilgisi _oturum = new();
    private readonly SabitSaat _saat = new(new DateTime(2026, 11, 29, 10, 0, 0));
    private readonly SevkiyatServisi _servis;

    private readonly Urun _su;
    private readonly Urun _cay;

    public SevkiyatServisiTestleri()
    {
        _bayiler.Kayitlar.Add(TestYardimci.IdVer(new Bayi { BayiKodu = "BAY001", Unvan = "Ak Ticaret", VergiNo = "1111111111", BolgeId = 1 }, 1));

        // İki ürün: Su (stok 50), Çay (stok 5).
        _su = TestYardimci.IdVer(new Urun { UrunKodu = "SU-05", Ad = "Su 5 L", ListeFiyati = 100, KategoriId = 1 }, 1);
        _su.StokGir(50);
        _cay = TestYardimci.IdVer(new Urun { UrunKodu = "CAY-1", Ad = "Çay 1 kg", ListeFiyati = 200, KategoriId = 1 }, 2);
        _cay.StokGir(5);

        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Test", KullaniciAdi = "test", Rol = KullaniciRolu.Admin }, 1), _saat.GetUtcNow().DateTime);

        _siparisler = new SahteSiparisRepository(_bayiler);
        var log = new IslemLogServisi(_loglar, _oturum, _saat);
        _servis = new SevkiyatServisi(_siparisler, _sevkiyatlar, _stokHareketleri, log, _oturum, _saat);
    }

    // Sahte veritabanına sipariş koyar. onayli: true ise durumu "Onaylandı" yapılır.
    // params: (urun, miktar) çiftlerini virgülle istediğimiz kadar verebiliriz.
    private Siparis SiparisEkle(bool onayli, params (Urun urun, int miktar)[] kalemler)
    {
        var s = new Siparis { BayiId = 1, KullaniciId = 1, SiparisNo = "SIP2026000001" };
        foreach (var (urun, miktar) in kalemler) s.KalemEkle(urun, miktar, 0);
        if (onayli) s.DurumDegistir(SiparisDurumu.Onaylandi);
        _siparisler.EkleAsync(s);   // Sahte depo Id = 1 verir.
        return s;
    }

    // Malı götüren belli olmadan sevk edilemez; yola çıkaran ve teslimi kaydeden kullanıcı otomatik yazılır.
    [Fact]
    public async Task Sevkiyat_KisilerKaydedilir()
    {
        var s = SiparisEkle(true, (_su, 10));

        var kisisiz = await _servis.SevkEtAsync(s.Id, aracPlaka: "34 ABC 12", goturen: "  ");
        Assert.False(kisisiz.Basarili);
        Assert.Equal((50, SiparisDurumu.Onaylandi), (_su.StokMiktari, s.Durum));

        Assert.True((await _servis.SevkEtAsync(s.Id, goturen: " Ali Şoför ")).Basarili);
        var sevk = Assert.Single(_sevkiyatlar.Kayitlar);
        Assert.Equal(("Ali Şoför", 1, null), (sevk.Goturen, sevk.SevkEdenId, sevk.TeslimEdenId));

        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Depo", KullaniciAdi = "depo", Rol = KullaniciRolu.Depo }, 7), _saat.GetUtcNow().DateTime);
        Assert.True((await _servis.TeslimEtAsync(s.Id)).Basarili);
        Assert.Equal((1, 7), (sevk.SevkEdenId, sevk.TeslimEdenId));
    }

    // Kargoyla gidiyorsa kişi yerine kargo firması yeterli.
    [Fact]
    public async Task SevkEt_KargoFirmasiYazilirsa_KisiSart_Degil()
    {
        var s = SiparisEkle(true, (_su, 1));
        var sonuc = await _servis.SevkEtAsync(s.Id, kargoFirmasi: "Hızlı Kargo");
        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal("Hızlı Kargo", sonuc.Veri!.GoturenAdi);
    }

    [Fact]
    public async Task SevkEt_StokDuser_VeDurumSevkEdildiOlur()
    {
        var s = SiparisEkle(true, (_su, 10));

        var sonuc = await _servis.SevkEtAsync(s.Id, aracPlaka: "34 abc 12", goturen: " Ali Şoför ");

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(40, _su.StokMiktari);                     // 50 - 10
        Assert.Equal(SiparisDurumu.SevkEdildi, s.Durum);
        Assert.Equal("34 ABC 12", sonuc.Veri!.AracPlaka);      // Plaka büyük harfe çevrildi
        Assert.Single(_sevkiyatlar.Kayitlar);
    }

    [Fact]
    public async Task SevkEt_HerKalemIcinStokCikisHareketiYazilir()
    {
        var s = SiparisEkle(true, (_su, 10), (_cay, 2));

        await _servis.SevkEtAsync(s.Id, goturen: "Ali Şoför");

        Assert.Equal(2, _stokHareketleri.Kayitlar.Count);
        // All: Listedeki her kayıt şartı sağlıyor mu?
        Assert.All(_stokHareketleri.Kayitlar, h => Assert.Equal(StokHareketTipi.Cikis, h.HareketTipi));
    }

    [Fact]
    public async Task OnaylanmamisSiparis_SevkEdilemez()
    {
        var s = SiparisEkle(false, (_su, 10));   // Beklemede

        var sonuc = await _servis.SevkEtAsync(s.Id, goturen: "Ali Şoför");

        Assert.False(sonuc.Basarili);
        Assert.Equal(50, _su.StokMiktari);       // Stok değişmedi
        Assert.Empty(_sevkiyatlar.Kayitlar);
    }

    [Fact]
    public async Task BirUrundeStokYetmezse_HicbirUrununStoguDusmez()
    {
        // Su yeterli (50 ≥ 10) ama çay yetersiz (5 < 8).
        var s = SiparisEkle(true, (_su, 10), (_cay, 8));

        var sonuc = await _servis.SevkEtAsync(s.Id, goturen: "Ali Şoför");

        Assert.False(sonuc.Basarili);
        Assert.Contains("stok yetersiz", sonuc.Mesaj);
        Assert.Equal(50, _su.StokMiktari);       // Su'ya da dokunulmadı (ya hep ya hiç)
        Assert.Equal(5, _cay.StokMiktari);
        Assert.Equal(SiparisDurumu.Onaylandi, s.Durum);
        Assert.Empty(_stokHareketleri.Kayitlar);
    }

    [Fact]
    public async Task SatisPersoneli_SevkEdemez()
    {
        var s = SiparisEkle(true, (_su, 10));
        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Satış", KullaniciAdi = "satis", Rol = KullaniciRolu.Satis }, 2), _saat.GetUtcNow().DateTime);

        var sonuc = await _servis.SevkEtAsync(s.Id, goturen: "Ali Şoför");

        Assert.False(sonuc.Basarili);
        Assert.Equal(50, _su.StokMiktari);
    }

    [Fact]
    public async Task TeslimEt_DurumTeslimEdildiOlur_VeTarihYazilir()
    {
        var s = SiparisEkle(true, (_su, 10));
        await _servis.SevkEtAsync(s.Id, goturen: "Ali Şoför");

        var sonuc = await _servis.TeslimEtAsync(s.Id);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(SiparisDurumu.TeslimEdildi, s.Durum);
        Assert.Equal(new DateTime(2026, 11, 29, 10, 0, 0), sonuc.Veri!.TeslimTarihi);
    }

    [Fact]
    public async Task SevkEdilmemisSiparis_TeslimEdilemez()
    {
        var s = SiparisEkle(true, (_su, 10));

        var sonuc = await _servis.TeslimEtAsync(s.Id);

        Assert.False(sonuc.Basarili);
        Assert.Equal(SiparisDurumu.Onaylandi, s.Durum);
    }
}
