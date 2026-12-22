using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Exceptions;

namespace BayiAI.Tests;

// Ortalama alış fiyatı ve kâr hesabı testleri.
public class KarTestleri
{
    private readonly SahteRepository<Bayi> _bayiler = new();
    private readonly SahteSiparisRepository _siparisler;
    private readonly SahteRepository<Masraf> _masraflar = new();
    private readonly SahteRepository<CariHareket> _cariHareketler = new();
    private readonly SahteRepository<Urun> _urunDeposu = new();
    private readonly OturumBilgisi _oturum = new();
    private readonly SabitSaat _saat = new(new DateTime(2026, 11, 30, 10, 0, 0));
    private readonly KarServisi _kar;
    private readonly Urun _su;

    public KarTestleri()
    {
        _bayiler.Kayitlar.Add(TestYardimci.IdVer(new Bayi { BayiKodu = "BAY001", Unvan = "Ak Ticaret", BolgeId = 1 }, 1));
        _siparisler = new SahteSiparisRepository(_bayiler);
        _su = TestYardimci.IdVer(new Urun { UrunKodu = "SU-05", Ad = "Su 5 L", ListeFiyati = 100, KdvOrani = 20, KategoriId = 1 }, 1);
        _urunDeposu.Kayitlar.Add(_su);
        _kar = new KarServisi(_siparisler, _bayiler, _masraflar, _cariHareketler, _urunDeposu, _oturum, _saat);
        GirisYap(KullaniciRolu.Admin);
    }

    private void GirisYap(KullaniciRolu rol) =>
        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Test", KullaniciAdi = "test", Rol = rol }, 5), _saat.GetUtcNow().DateTime);

    private Siparis SiparisEkle(Urun urun, int miktar, decimal iskonto = 0, bool sevk = true)
    {
        var s = new Siparis { BayiId = 1, KullaniciId = 5, SiparisNo = "SIP", SiparisTarihi = new DateTime(2026, 11, 10) };
        s.KalemEkle(urun, miktar, iskonto);
        if (sevk)
        {
            s.DurumDegistir(SiparisDurumu.Onaylandi);
            s.DurumDegistir(SiparisDurumu.SevkEdildi);
        }
        _siparisler.EkleAsync(s);
        return s;
    }

    private async Task<KarRaporu> Rapor()
    {
        var sonuc = await _kar.RaporAsync(new DateTime(2026, 11, 1), new DateTime(2026, 11, 30));
        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        return sonuc.Veri!;
    }

    // ---------- İade ----------

    private void IadeEkle(decimal tutar, Urun? urun = null, int? miktar = null, decimal? maliyet = null, DateTime? tarih = null, decimal? kdvHaric = null) =>
        _cariHareketler.Kayitlar.Add(new CariHareket(1, CariIslemTipi.Iade, 0, tutar, "iade", tarih ?? new DateTime(2026, 11, 20))
        {
            IadeUrunId = urun?.Id, IadeMiktar = miktar, IadeKdvHaric = kdvHaric ?? Math.Round(tutar / 1.2m, 2), IadeBirimMaliyet = maliyet
        });

    // 10 adet satıldı (1.000 TL, maliyet 600), 3 adedi geri geldi (300 TL, maliyet 180): kâr 7 adedin kârı olmalı.
    [Fact]
    public async Task UrunluIade_SatisiVeMaliyetiDusurur()
    {
        _su.AlisFiyatiBelirle(60);
        SiparisEkle(_su, 10);
        IadeEkle(360, _su, 3, 60);

        var r = await Rapor();

        Assert.Equal(700m, r.Satis);
        Assert.Equal(420m, r.Maliyet);
        Assert.Equal(280m, r.BrutKar);
        Assert.Equal(300m, r.Iade);
        Assert.Equal(7, Assert.Single(r.Urunler).Miktar);
        Assert.Equal(280m, Assert.Single(r.Bayiler).Kar);
        Assert.Equal(280m, Assert.Single(r.Aylar).Kar);
    }

    // Fiyat farkında mal geri gelmez: Sadece satış düşer, ürün tablosunda ayrı satırda görünür.
    [Fact]
    public async Task FiyatFarki_SadeceSatisiDusurur_AyriSatirdaGorunur()
    {
        _su.AlisFiyatiBelirle(60);
        SiparisEkle(_su, 10);
        IadeEkle(120);

        var r = await Rapor();

        Assert.Equal(300m, r.BrutKar);   // 400 - 100
        Assert.Equal(2, r.Urunler.Count);
        Assert.Equal(-100m, r.Urunler.Single(u => u.Ad.StartsWith("Fiyat farkı")).Kar);
        Assert.Equal(r.BrutKar, r.Urunler.Sum(u => u.Kar));
        Assert.Equal(r.BrutKar, r.Bayiler.Sum(u => u.Kar));
    }

    [Fact]
    public async Task BaskaAyinIadesi_VeMaliyetiBilinmeyenIade_KariDegistirmez()
    {
        _su.AlisFiyatiBelirle(60);
        SiparisEkle(_su, 10);
        IadeEkle(120, tarih: new DateTime(2026, 12, 1));
        IadeEkle(120, _su, 1, maliyet: null);

        var r = await Rapor();

        Assert.Equal(400m, r.BrutKar);
        Assert.Equal(0m, r.Iade);
    }

    // ---------- Ortalama alış fiyatı ----------

    [Fact]
    public void StokGir_AgirlikliOrtalamaHesaplar()
    {
        _su.StokGir(100, 10);
        _su.StokGir(50, 16);          // (100×10 + 50×16) / 150 = 12
        Assert.Equal(12m, _su.AlisFiyati);

        _su.StokGir(50);              // Fiyatsız giriş (iade gibi) ortalamayı bozmaz
        Assert.Equal(12m, _su.AlisFiyati);
        Assert.Equal(200, _su.StokMiktari);
    }

    // Eski stoğun maliyeti bilinmiyorsa 0 TL sayılıp ortalama düşürülmez.
    [Fact]
    public void StokGir_OncekiFiyatBilinmiyorsa_YeniFiyatOrtalamaOlur()
    {
        _su.StokGir(100);
        _su.StokGir(50, 16);
        Assert.Equal(16m, _su.AlisFiyati);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void StokGir_GecersizAlisFiyati_HataVerir_StokDegismez(int fiyat)
    {
        Assert.Throws<IsKuraliException>(() => _su.StokGir(10, fiyat));
        Assert.Equal(0, _su.StokMiktari);
    }

    // ---------- Kâr ----------

    [Fact]
    public async Task Rapor_BrutVeNetKariHesaplar()
    {
        _su.AlisFiyatiBelirle(60);
        SiparisEkle(_su, 10, iskonto: 10);     // Satış 10×100×0,90 = 900 (KDV hariç), maliyet 600
        _masraflar.Kayitlar.Add(new Masraf { Tarih = new DateTime(2026, 11, 5), Kategori = "Kira", Tutar = 100 });
        _masraflar.Kayitlar.Add(new Masraf { Tarih = new DateTime(2026, 10, 31), Kategori = "Kira", Tutar = 999 });   // Dönem dışı

        var r = await Rapor();

        Assert.Equal((900m, 600m, 300m, 100m, 200m), (r.Satis, r.Maliyet, r.BrutKar, r.Masraf, r.NetKar));
        var urun = Assert.Single(r.Urunler);
        Assert.Equal(33.3m, urun.MarjYuzde);
        Assert.Equal("Ak Ticaret", Assert.Single(r.Bayiler).Ad);
        Assert.Equal("Kasım 2026", Assert.Single(r.Aylar).Ad);
    }

    // Satıştan sonra alış fiyatı artarsa eski satışın kârı değişmemeli.
    [Fact]
    public async Task Rapor_SatisAnindakiMaliyetiKullanir()
    {
        _su.AlisFiyatiBelirle(60);
        SiparisEkle(_su, 1);
        _su.AlisFiyatiBelirle(90);

        Assert.Equal(40m, (await Rapor()).BrutKar);
    }

    [Fact]
    public async Task Rapor_SevkEdilmeyenSiparisiSaymaz()
    {
        _su.AlisFiyatiBelirle(60);
        SiparisEkle(_su, 5, sevk: false);

        Assert.Equal(0m, (await Rapor()).Satis);
    }

    // Alış fiyatı bilinmeyen ürün "maliyeti 0" sayılmaz; kâra katılmaz ve ayrıca bildirilir.
    [Fact]
    public async Task Rapor_AlisFiyatiOlmayanUrun_KaraKatilmaz()
    {
        SiparisEkle(_su, 3);

        var r = await Rapor();
        Assert.Equal(0m, r.BrutKar);
        Assert.Equal(300m, r.MaliyetsizSatis);
        Assert.Equal("Su 5 L", Assert.Single(r.MaliyetsizUrunler));

        // Fiyat sonradan girilince eski satış da hesaba girer.
        _su.AlisFiyatiBelirle(70);
        r = await Rapor();
        Assert.Equal(90m, r.BrutKar);
        Assert.Equal(0m, r.MaliyetsizSatis);
    }

    [Theory]
    [InlineData(KullaniciRolu.Satis)]
    [InlineData(KullaniciRolu.Depo)]
    public async Task Rapor_YetkisizRolGoremez(KullaniciRolu rol)
    {
        GirisYap(rol);
        Assert.False((await _kar.RaporAsync(new DateTime(2026, 11, 1), new DateTime(2026, 11, 30))).Basarili);
    }

    // Yeni üründe maliyet zorunlu; eski ürün düzenlenirken de kayıtlı maliyet yoksa istenir. Pasif üründen istenmez.
    [Fact]
    public async Task UrunKaydet_AlisFiyatiZorunlu()
    {
        GirisYap(KullaniciRolu.Admin);
        var urunler = new SahteRepository<Urun>();
        urunler.Kayitlar.Add(_su);
        var servis = new UrunServisi(urunler, new SahteRepository<StokHareket>(),
                                     new IslemLogServisi(new SahteRepository<IslemLog>(), _oturum, _saat), _oturum, _saat);
        Urun Yeni() => new() { UrunKodu = "CAY-1", Ad = "Çay", ListeFiyati = 200, KdvOrani = 20, KategoriId = 1 };

        foreach (decimal? fiyat in new decimal?[] { null, 0m })
        {
            var sonuc = await servis.KaydetAsync(Yeni(), fiyat);
            Assert.False(sonuc.Basarili);
            Assert.Contains("Alış fiyatı", sonuc.Mesaj);
        }
        Assert.True((await servis.KaydetAsync(Yeni(), 120)).Basarili);
        Assert.Equal(120m, urunler.Kayitlar[^1].AlisFiyati);

        Urun eski = TestYardimci.IdVer(new Urun { UrunKodu = "SU-05", Ad = "Su", ListeFiyati = 100, KdvOrani = 20, KategoriId = 1 }, 1);
        Assert.False((await servis.KaydetAsync(eski)).Basarili);
        eski.AktifMi = false;
        Assert.True((await servis.KaydetAsync(eski)).Basarili);
    }

    // Muhasebe mevcut ürünün alış fiyatını girer; kartın kalanını değiştiremez. Satış ve Depo giremez.
    [Fact]
    public async Task AlisFiyatiKaydet_MuhasebeGirer_DigerleriGiremez()
    {
        var urunler = new SahteRepository<Urun>();
        urunler.Kayitlar.Add(_su);
        var servis = new UrunServisi(urunler, new SahteRepository<StokHareket>(),
                                     new IslemLogServisi(new SahteRepository<IslemLog>(), _oturum, _saat), _oturum, _saat);

        foreach (var rol in new[] { KullaniciRolu.Satis, KullaniciRolu.Depo })
        {
            GirisYap(rol);
            Assert.False((await servis.AlisFiyatiKaydetAsync(1, 60)).Basarili);
        }
        Assert.Equal(0m, _su.AlisFiyati);

        GirisYap(KullaniciRolu.Muhasebe);
        Assert.False((await servis.AlisFiyatiKaydetAsync(1, 0)).Basarili);
        Assert.False((await servis.AlisFiyatiKaydetAsync(99, 60)).Basarili);
        Assert.True((await servis.AlisFiyatiKaydetAsync(1, 60)).Basarili);
        Assert.Equal((60m, 100m), (_su.AlisFiyati, _su.ListeFiyati));
        Assert.False((await servis.KaydetAsync(_su, 70)).Basarili);
    }

    // Muhasebe kârı görür ama ürün ekleyemez ve stok giremez.
    [Fact]
    public async Task Muhasebe_KariGorur_AmaUrunEkleyemez()
    {
        _su.AlisFiyatiBelirle(60);
        SiparisEkle(_su, 1);
        GirisYap(KullaniciRolu.Muhasebe);

        Assert.Equal(40m, (await Rapor()).BrutKar);
        Assert.False(_oturum.YetkiVarMi(Yetki.UrunDuzenle));
        Assert.False(_oturum.YetkiVarMi(Yetki.StokIslem));
    }

    // Depo gelen malın ve yeni ürünün alış fiyatını yazar; ortalamayı mesajda görmez, kayıtlı maliyetin üzerine yazamaz.
    [Fact]
    public async Task Depo_AlisFiyatiYazar_AmaMaliyetiGormez()
    {
        GirisYap(KullaniciRolu.Depo);
        var urunler = new SahteRepository<Urun>();
        urunler.Kayitlar.Add(_su);
        _su.AlisFiyatiBelirle(60);
        var servis = new UrunServisi(urunler, new SahteRepository<StokHareket>(),
                                     new IslemLogServisi(new SahteRepository<IslemLog>(), _oturum, _saat), _oturum, _saat);
        Urun Kart(int id) => TestYardimci.IdVer(new Urun { UrunKodu = $"K-{id}", Ad = "Su", ListeFiyati = 100, KdvOrani = 20, KategoriId = 1 }, id);

        Assert.False((await servis.KaydetAsync(Kart(0))).Basarili);              // Yeni üründe maliyet zorunlu
        Assert.True((await servis.KaydetAsync(Kart(0), 45)).Basarili);
        Assert.Equal(45m, urunler.Kayitlar[^1].AlisFiyati);

        Assert.False((await servis.KaydetAsync(Kart(1), 10)).Basarili);
        Assert.True((await servis.KaydetAsync(Kart(1))).Basarili);
        Assert.Equal(60m, _su.AlisFiyati);

        await servis.StokGirisAsync(1, 100, null);                               // Fiyat bilinmiyor: Ortalama değişmez
        var giris = await servis.StokGirisAsync(1, 100, null, 80);               // (100×60 + 100×80) / 200 = 70
        Assert.True(giris.Basarili);
        Assert.DoesNotContain("ortalama", giris.Mesaj, StringComparison.OrdinalIgnoreCase);
        Assert.Equal((70m, 200), (_su.AlisFiyati, _su.StokMiktari));
    }

    // Kart kaydederken alış fiyatı verilmezse (null) stok girişiyle oluşan ortalama korunur.
    [Fact]
    public async Task UrunKaydet_AlisFiyatiVerilmezse_OrtalamaKorunur()
    {
        GirisYap(KullaniciRolu.Admin);
        var urunler = new SahteRepository<Urun>();
        urunler.Kayitlar.Add(_su);
        var servis = new UrunServisi(urunler, new SahteRepository<StokHareket>(),
                                     new IslemLogServisi(new SahteRepository<IslemLog>(), _oturum, _saat), _oturum, _saat);
        Assert.True((await servis.StokGirisAsync(1, 10, null, 55)).Basarili);

        var ekrandaki = TestYardimci.IdVer(new Urun { UrunKodu = "SU-05", Ad = "Su 5 L", ListeFiyati = 110, KdvOrani = 20, KategoriId = 1 }, 1);
        Assert.True((await servis.KaydetAsync(ekrandaki)).Basarili);
        Assert.Equal((110m, 55m), (_su.ListeFiyati, _su.AlisFiyati));

        Assert.True((await servis.KaydetAsync(ekrandaki, 58)).Basarili);
        Assert.Equal(58m, _su.AlisFiyati);
        Assert.False((await servis.KaydetAsync(ekrandaki, -1)).Basarili);
    }
}
