using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;

namespace BayiAI.Tests;

// CariServisi testleri: bakiye, ekstre (devir ve yürüyen bakiye), iade.
public class CariServisiTestleri
{
    private readonly SahteRepository<CariHareket> _cariHareketler = new();
    private readonly SahteRepository<Bayi> _bayiler = new();
    private readonly SahteRepository<IslemLog> _loglar = new();
    private readonly OturumBilgisi _oturum = new();
    private readonly SabitSaat _saat = new(new DateTime(2026, 11, 29, 10, 0, 0));
    private readonly CariServisi _servis;

    public CariServisiTestleri()
    {
        _bayiler.Kayitlar.Add(TestYardimci.IdVer(new Bayi { BayiKodu = "BAY001", Unvan = "Ak Ticaret", VergiNo = "1111111111", BolgeId = 1 }, 1));
        _bayiler.Kayitlar.Add(TestYardimci.IdVer(new Bayi { BayiKodu = "BAY002", Unvan = "Mavi Gıda", VergiNo = "2222222222", BolgeId = 1 }, 2));

        // Ak Ticaret'in hareketleri:
        //  Ekim:  15.10 fatura 1000 borç, 20.10 tahsilat 300 alacak  → Ekim sonu bakiye 700 (Kasım'a devir)
        //  Kasım: 05.11 fatura 500 borç,  25.11 tahsilat 200 alacak  → Kasım sonu bakiye 1000
        Ekle(1, CariIslemTipi.Fatura, 1000, 0, new DateTime(2026, 10, 15));
        Ekle(1, CariIslemTipi.Tahsilat, 0, 300, new DateTime(2026, 10, 20));
        Ekle(1, CariIslemTipi.Fatura, 500, 0, new DateTime(2026, 11, 5));
        Ekle(1, CariIslemTipi.Tahsilat, 0, 200, new DateTime(2026, 11, 25, 16, 30, 0));   // Günün sonuna yakın saat

        // Başka bayinin hareketi: Ak Ticaret'in hesabına karışmamalı.
        Ekle(2, CariIslemTipi.Fatura, 9999, 0, new DateTime(2026, 11, 10));

        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Test", KullaniciAdi = "test", Rol = KullaniciRolu.Muhasebe }, 1), _saat.GetUtcNow().DateTime);

        var log = new IslemLogServisi(_loglar, _oturum, _saat);
        _servis = new CariServisi(_cariHareketler, _bayiler, log, _oturum, _saat);
    }

    // Kısa yol: Belirli tarihli cari hareket ekler.
    private void Ekle(int bayiId, CariIslemTipi tip, decimal borc, decimal alacak, DateTime tarih) =>
        _cariHareketler.EkleAsync(new CariHareket(bayiId, tip, borc, alacak, tarih: tarih));

    [Fact]
    public async Task Bakiye_BorcEksiAlacaktir()
    {
        var sonuc = await _servis.BakiyeAsync(1);

        // 1000 - 300 + 500 - 200 = 1000
        Assert.Equal(1000m, sonuc.Veri);
    }

    [Fact]
    public async Task Ekstre_DeviriDogruHesaplar()
    {
        var sonuc = await _servis.EkstreAsync(1, new DateTime(2026, 11, 1), new DateTime(2026, 11, 30));

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var e = sonuc.Veri!;
        Assert.Equal(700m, e.Devir);              // Ekim'den kalan
        Assert.Equal(2, e.Satirlar.Count);        // Kasım'daki 2 hareket (diğer bayininki yok)
        Assert.Equal(500m, e.ToplamBorc);
        Assert.Equal(200m, e.ToplamAlacak);
        Assert.Equal(1000m, e.SonBakiye);         // 700 + 500 - 200
    }

    [Fact]
    public async Task Ekstre_YuruyenBakiyeHerSatirdaDogru()
    {
        var e = (await _servis.EkstreAsync(1, new DateTime(2026, 11, 1), new DateTime(2026, 11, 30))).Veri!;

        Assert.Equal(1200m, e.Satirlar[0].Bakiye);   // 700 + 500
        Assert.Equal(1000m, e.Satirlar[1].Bakiye);   // 1200 - 200
    }

    [Fact]
    public async Task Ekstre_BitisGunununTamaminiKapsar()
    {
        // Bitiş 25.11: O günün 16:30'daki tahsilatı da listede olmalı (BETWEEN tuzağı olmamalı).
        var e = (await _servis.EkstreAsync(1, new DateTime(2026, 11, 1), new DateTime(2026, 11, 25))).Veri!;

        Assert.Equal(2, e.Satirlar.Count);
    }

    [Fact]
    public async Task Ekstre_BitisBaslangictanOnceOlamaz()
    {
        var sonuc = await _servis.EkstreAsync(1, new DateTime(2026, 11, 30), new DateTime(2026, 11, 1));

        Assert.False(sonuc.Basarili);
    }

    [Fact]
    public async Task Iade_AlacakYazar_BakiyeDuser()
    {
        var sonuc = await _servis.IadeAsync(1, 150, "Hasarlı ürün iadesi");

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(CariIslemTipi.Iade, sonuc.Veri!.IslemTipi);
        Assert.Equal(850m, (await _servis.BakiyeAsync(1)).Veri);   // 1000 - 150
    }

    [Fact]
    public async Task Iade_AciklamasizYapilamaz()
    {
        var sonuc = await _servis.IadeAsync(1, 150, "  ");

        Assert.False(sonuc.Basarili);
    }

    // Ürünlü iade testleri için: Ak Ticaret'e 10 adet su sevk edilmiş, 5 adet çayın siparişi ise beklemede.
    private (CariServisi Servis, Urun Su, SahteRepository<StokHareket> Hareketler) UrunluIadeHazirla()
    {
        var su = TestYardimci.IdVer(new Urun { UrunKodu = "SU-05", Ad = "Su 5 L", ListeFiyati = 100, KdvOrani = 20, KategoriId = 1 }, 1);
        var cay = TestYardimci.IdVer(new Urun { UrunKodu = "CAY-1", Ad = "Çay", ListeFiyati = 100, KdvOrani = 20, KategoriId = 1 }, 2);
        su.StokGir(40);
        var urunler = new SahteRepository<Urun>();
        urunler.Kayitlar.AddRange(new[] { su, cay });

        var siparisler = new SahteSiparisRepository(_bayiler);
        var sevkli = new Siparis { BayiId = 1, KullaniciId = 1, SiparisNo = "S1", SiparisTarihi = new DateTime(2026, 11, 1) };
        sevkli.KalemEkle(su, 10, 0);
        sevkli.DurumDegistir(SiparisDurumu.Onaylandi);
        sevkli.DurumDegistir(SiparisDurumu.SevkEdildi);
        var bekleyen = new Siparis { BayiId = 1, KullaniciId = 1, SiparisNo = "S2", SiparisTarihi = new DateTime(2026, 11, 2) };
        bekleyen.KalemEkle(cay, 5, 0);
        siparisler.EkleAsync(sevkli);
        siparisler.EkleAsync(bekleyen);

        var hareketler = new SahteRepository<StokHareket>();
        var servis = new CariServisi(_cariHareketler, _bayiler, new IslemLogServisi(_loglar, _oturum, _saat), _oturum, _saat,
                                     siparisler, urunler, hareketler);
        return (servis, su, hareketler);
    }

    [Fact]
    public async Task UrunluIade_StokArtar_HareketYazilir_BakiyeDuser()
    {
        var (servis, su, hareketler) = UrunluIadeHazirla();

        var sonuc = await servis.IadeAsync(1, 240, "Hasarlı koli", urunId: 1, miktar: 2);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(42, su.StokMiktari);
        var hareket = Assert.Single(hareketler.Kayitlar);
        Assert.Equal(StokHareketTipi.Giris, hareket.HareketTipi);
        Assert.Equal(2, hareket.Miktar);
        Assert.Equal(760m, (await servis.BakiyeAsync(1)).Veri);   // 1000 - 240

        // Kâr raporunun iadeyi düşebilmesi için ürün, miktar ve KDV'siz tutar da kayda yazılır.
        var cari = _cariHareketler.Kayitlar[^1];
        Assert.Equal(1, cari.IadeUrunId);
        Assert.Equal(2, cari.IadeMiktar);
        Assert.Equal(Math.Round(240 / (1 + su.KdvOrani / 100m), 2), cari.IadeKdvHaric);
    }

    [Fact]
    public async Task UrunluIade_SevkEdilendenFazlaOlamaz_OncekiIadelerDusulur()
    {
        var (servis, su, _) = UrunluIadeHazirla();
        await servis.IadeAsync(1, 100, "İlk iade", urunId: 1, miktar: 7);

        var sonuc = await servis.IadeAsync(1, 100, "İkinci iade", urunId: 1, miktar: 4);   // 10 - 7 = 3 kaldı

        Assert.False(sonuc.Basarili);
        Assert.Contains("en fazla 3", sonuc.Mesaj);
        Assert.Equal(47, su.StokMiktari);
        Assert.Equal(900m, (await servis.BakiyeAsync(1)).Veri);   // İkinci iade cariye de yazılmadı
    }

    [Fact]
    public async Task UrunluIade_SevkEdilmemisUrunReddedilir()
    {
        var (servis, _, hareketler) = UrunluIadeHazirla();

        Assert.False((await servis.IadeAsync(1, 100, "Çay iadesi", urunId: 2, miktar: 1)).Basarili);
        Assert.False((await servis.IadeAsync(2, 100, "Başka bayi", urunId: 1, miktar: 1)).Basarili);
        Assert.Empty(hareketler.Kayitlar);
    }

    [Fact]
    public async Task UrunluIade_TutarHataliysa_StokDegismez()
    {
        var (servis, su, _) = UrunluIadeHazirla();

        Assert.False((await servis.IadeAsync(1, 0, "Tutar yok", urunId: 1, miktar: 2)).Basarili);
        Assert.Equal(40, su.StokMiktari);
    }

    [Fact]
    public async Task Iade_EksiTutarReddedilir()
    {
        var sonuc = await _servis.IadeAsync(1, -10, "Yanlış giriş");

        Assert.False(sonuc.Basarili);
        Assert.Equal(1000m, (await _servis.BakiyeAsync(1)).Veri);   // Bakiye değişmedi
    }

    [Fact]
    public async Task DepoPersoneli_CariGoremez()
    {
        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Depo", KullaniciAdi = "depo", Rol = KullaniciRolu.Depo }, 2), _saat.GetUtcNow().DateTime);

        var sonuc = await _servis.BakiyeAsync(1);

        Assert.False(sonuc.Basarili);
    }

    [Fact]
    public async Task TumBakiyeler_HerBayiIcinAyriHesaplanir()
    {
        var sonuc = await _servis.TumBakiyelerAsync();

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(1000m, sonuc.Veri![1]);   // Ak Ticaret
        Assert.Equal(9999m, sonuc.Veri[2]);    // Mavi Gıda
        Assert.Equal(2, sonuc.Veri.Count);
    }

    [Fact]
    public async Task TumBakiyeler_DepoRoluGoremez()
    {
        var oturum = new OturumBilgisi();
        oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Depo", KullaniciAdi = "depo", Rol = KullaniciRolu.Depo }, 2), _saat.GetUtcNow().DateTime);
        var servis = new CariServisi(_cariHareketler, _bayiler, new IslemLogServisi(_loglar, oturum, _saat), oturum, _saat);

        var sonuc = await servis.TumBakiyelerAsync();

        Assert.False(sonuc.Basarili);
    }
}
