using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Exceptions;
using BayiAI.Core.Interfaces;

namespace BayiAI.Tests;

// SiparisServisi'nin iş kurallarını test eder: iskonto, KDV, risk limiti, stok, durum geçişleri, yetki.
// Veritabanı yok; her şey bellekteki sahte depolarla çalışır.
public class SiparisServisiTestleri
{
    private readonly SahteRepository<Bayi> _bayiler = new();
    private readonly SahteRepository<Urun> _urunler = new();
    private readonly SahteRepository<CariHareket> _cariHareketler = new();
    private readonly SahteRepository<Fatura> _faturalar = new();
    private readonly SahteRepository<NumaraSerisi> _seriler = new();
    private readonly SahteRepository<IslemLog> _loglar = new();
    private readonly SahteSiparisRepository _siparisler;
    private readonly OturumBilgisi _oturum = new();
    private readonly SabitSaat _saat = new(new DateTime(2026, 11, 29, 10, 0, 0));
    private readonly SiparisServisi _servis;

    // Testlerde sık kullandığımız bayi ve ürün. Her test başında yeniden oluşur.
    private readonly Bayi _bayi;
    private readonly Urun _su;

    // Her testten önce çalışır: Sahte veritabanını doldurur ve servisi kurar.
    public SiparisServisiTestleri()
    {
        // Bayi: %10 iskonto, risk limiti 0 (yani limit yok). Testler gerektiğinde limiti değiştirir.
        _bayi = TestYardimci.IdVer(new Bayi
        {
            BayiKodu = "BAY001", Unvan = "Ak Ticaret", VergiNo = "1111111111", BolgeId = 1,
            IskontoOrani = 10, RiskLimiti = 0
        }, 1);
        _bayiler.Kayitlar.Add(_bayi);

        // Ürün: 100 TL, KDV %20, stokta 50 adet.
        _su = TestYardimci.IdVer(new Urun { UrunKodu = "SU-05", Ad = "Su 5 L", ListeFiyati = 100, KdvOrani = 20, KategoriId = 1 }, 1);
        _su.StokGir(50);
        _urunler.Kayitlar.Add(_su);

        // Satışa kapalı (pasif) ürün.
        var pasif = TestYardimci.IdVer(new Urun { UrunKodu = "ESKI-01", Ad = "Eski Ürün", ListeFiyati = 50, KategoriId = 1, AktifMi = false }, 2);
        _urunler.Kayitlar.Add(pasif);

        // Sipariş numara serisi: SIP2026000001, SIP2026000002...
        _seriler.Kayitlar.Add(new NumaraSerisi { Kod = NumaraServisi.Siparis, Onek = "SIP", Yil = 2026, Uzunluk = 6 });

        // Admin olarak giriş yapmış sayıyoruz (Admin'in her yetkisi var).
        GirisYap(KullaniciRolu.Admin);

        _siparisler = new SahteSiparisRepository(_bayiler);
        var log = new IslemLogServisi(_loglar, _oturum, _saat);
        var numara = new NumaraServisi(_seriler, _saat);
        _servis = new SiparisServisi(_siparisler, _bayiler, _urunler, _cariHareketler, _faturalar, numara, log, _oturum, _saat);
    }

    // Verilen rolle oturum açar. Yetki testlerinde rolü değiştirmek için kullanıyoruz.
    private void GirisYap(KullaniciRolu rol)
    {
        var kullanici = TestYardimci.IdVer(new Kullanici { AdSoyad = "Test Kullanıcı", KullaniciAdi = "test", Rol = rol }, 1);
        _oturum.Baslat(kullanici, _saat.GetUtcNow().DateTime);
    }

    // Kısa yol: Bayiye "miktar" adet su siparişi oluşturur.
    private Task<IslemSonucu<Siparis>> SuSiparisiVer(int miktar) =>
        _servis.OlusturAsync(_bayi.Id, new List<SiparisKalemGirdi> { new(_su.Id, miktar) });

    // ---------- OLUŞTURMA ----------

    [Fact]
    public async Task Olustur_IskontoVeKdvDogruHesaplanir()
    {
        // 2 adet x 100 TL = 200 TL. %10 iskonto → 180 TL. KDV %20 → 36 TL. Genel toplam 216 TL.
        var sonuc = await SuSiparisiVer(2);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var s = sonuc.Veri!;
        Assert.Equal(180m, s.AraToplam);
        Assert.Equal(20m, s.IskontoTutari);
        Assert.Equal(36m, s.KdvTutari);
        Assert.Equal(216m, s.GenelToplam);
        Assert.Equal("SIP2026000001", s.SiparisNo);
        Assert.Equal(SiparisDurumu.Beklemede, s.Durum);
        Assert.Single(_siparisler.Kayitlar);   // Sipariş kaydedildi
        Assert.Single(_loglar.Kayitlar);       // İşlem loglandı
    }

    [Fact]
    public async Task Olustur_StokDusmez()
    {
        // Stok siparişte değil, sevkiyatta düşer.
        await SuSiparisiVer(10);

        Assert.Equal(50, _su.StokMiktari);
    }

    [Fact]
    public async Task PasifBayiye_SiparisGirilemez()
    {
        _bayi.AktifMi = false;

        var sonuc = await SuSiparisiVer(1);

        Assert.False(sonuc.Basarili);
        Assert.Contains("pasif", sonuc.Mesaj);
        Assert.Empty(_siparisler.Kayitlar);
    }

    [Fact]
    public async Task PasifUrun_SipariseEklenemez()
    {
        var sonuc = await _servis.OlusturAsync(_bayi.Id, new List<SiparisKalemGirdi> { new(2, 1) });

        Assert.False(sonuc.Basarili);
        Assert.Contains("satışa kapalı", sonuc.Mesaj);
    }

    [Fact]
    public async Task KalemsizSiparis_Olusturulamaz()
    {
        var sonuc = await _servis.OlusturAsync(_bayi.Id, new List<SiparisKalemGirdi>());

        Assert.False(sonuc.Basarili);
        Assert.Empty(_siparisler.Kayitlar);
    }

    [Fact]
    public async Task SifirMiktar_Reddedilir()
    {
        // Miktar kontrolü Siparis.KalemEkle içinde; servis hatayı yakalayıp mesaja çevirmeli.
        var sonuc = await SuSiparisiVer(0);

        Assert.False(sonuc.Basarili);
        Assert.Contains("Miktar", sonuc.Mesaj);
    }

    [Fact]
    public async Task DepoPersoneli_SiparisGiremez()
    {
        GirisYap(KullaniciRolu.Depo);   // Depo rolünde SiparisGir yetkisi yok

        var sonuc = await SuSiparisiVer(1);

        Assert.False(sonuc.Basarili);
        Assert.Contains("yetkiniz yok", sonuc.Mesaj);
    }

    // ---------- RİSK LİMİTİ ----------

    [Fact]
    public async Task RiskLimitiAsilirsa_SiparisReddedilir_VeNumaraHarcanmaz()
    {
        // Limit 1000 TL, bayinin 900 TL borcu var. Yeni sipariş 216 TL → toplam 1116 TL > 1000 TL.
        _bayi.RiskLimiti = 1000;
        _cariHareketler.Kayitlar.Add(new CariHareket(_bayi.Id, CariIslemTipi.Fatura, borc: 900, alacak: 0));

        var sonuc = await SuSiparisiVer(2);

        Assert.False(sonuc.Basarili);
        Assert.Contains("risk limitini", sonuc.Mesaj);
        Assert.Empty(_siparisler.Kayitlar);
        Assert.Equal(0, _seriler.Kayitlar[0].SonNumara);   // Reddedilen sipariş numara harcamadı
    }

    [Fact]
    public async Task Tahsilat_BorcuAzaltir_SiparisKabulEdilir()
    {
        // 900 TL borç, 500 TL tahsilat → bakiye 400 TL. 400 + 216 = 616 TL < 1000 TL.
        _bayi.RiskLimiti = 1000;
        _cariHareketler.Kayitlar.Add(new CariHareket(_bayi.Id, CariIslemTipi.Fatura, borc: 900, alacak: 0));
        _cariHareketler.Kayitlar.Add(new CariHareket(_bayi.Id, CariIslemTipi.Tahsilat, borc: 0, alacak: 500));

        var sonuc = await SuSiparisiVer(2);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
    }

    [Fact]
    public async Task AcikSiparisler_RiskeDahilEdilir()
    {
        // Limit 400 TL. İlk sipariş 216 TL geçer. İkinci 216 TL ile toplam 432 TL olur → reddedilir.
        _bayi.RiskLimiti = 400;

        var ilk = await SuSiparisiVer(2);
        var ikinci = await _servis.OlusturAsync(_bayi.Id, new List<SiparisKalemGirdi> { new(_su.Id, 2) });

        Assert.True(ilk.Basarili, ilk.Mesaj);
        Assert.False(ikinci.Basarili);
    }

    [Fact]
    public async Task IptalEdilenSiparis_RiskeSayilmaz()
    {
        _bayi.RiskLimiti = 400;
        var ilk = await SuSiparisiVer(2);
        await _servis.IptalEtAsync(ilk.Veri!.Id);

        var ikinci = await SuSiparisiVer(2);

        Assert.True(ikinci.Basarili, ikinci.Mesaj);
    }

    [Fact]
    public async Task RiskLimitiSifirsa_KontrolYapilmaz()
    {
        // Limit 0 = limitsiz. Borç ne kadar büyük olursa olsun sipariş girilir.
        _cariHareketler.Kayitlar.Add(new CariHareket(_bayi.Id, CariIslemTipi.Fatura, borc: 1_000_000, alacak: 0));

        var sonuc = await SuSiparisiVer(2);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
    }

    [Fact]
    public async Task SevkEdilipFaturalanmamisSiparis_RiskeDahilEdilir()
    {
        // Limit 400 TL. İlk sipariş (216 TL) sevk edildi ama faturası yok → hâlâ risk sayılır.
        _bayi.RiskLimiti = 400;
        var ilk = (await SuSiparisiVer(2)).Veri!;
        ilk.DurumDegistir(SiparisDurumu.Onaylandi);
        ilk.DurumDegistir(SiparisDurumu.SevkEdildi);

        var ikinci = await SuSiparisiVer(2);   // 216 + 216 = 432 TL > 400 TL

        Assert.False(ikinci.Basarili);
    }

    [Fact]
    public async Task FaturalanmisSiparis_IkiKezSayilmaz()
    {
        // Limit 500 TL. İlk sipariş (216 TL) sevk edildi ve faturası kesildi → cari bakiyede 216 TL borç var.
        // Sipariş de ayrıca sayılsaydı 216 + 216 + 216 = 648 TL olurdu. Doğrusu 216 + 216 = 432 TL < 500 TL.
        _bayi.RiskLimiti = 500;
        var ilk = (await SuSiparisiVer(2)).Veri!;
        ilk.DurumDegistir(SiparisDurumu.Onaylandi);
        ilk.DurumDegistir(SiparisDurumu.SevkEdildi);
        var fatura = Fatura.SiparistenOlustur(ilk, "FTR2026000001", 30);
        await _faturalar.EkleAsync(fatura);
        _cariHareketler.Kayitlar.Add(new FaturaIslemi(fatura).HareketOlustur());

        var ikinci = await SuSiparisiVer(2);

        Assert.True(ikinci.Basarili, ikinci.Mesaj);
    }

    // ---------- ONAY ----------

    [Fact]
    public async Task Onayla_StokYeterliyse_DurumOnaylandiOlur()
    {
        var s = (await SuSiparisiVer(10)).Veri!;

        var sonuc = await _servis.OnaylaAsync(s.Id);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(SiparisDurumu.Onaylandi, s.Durum);
        Assert.Equal(50, _su.StokMiktari);   // Onayda da stok düşmez
    }

    [Fact]
    public async Task Onayla_StokYetersizse_Reddedilir()
    {
        var s = (await SuSiparisiVer(10)).Veri!;
        _su.StokDus(45);   // Sipariş girildikten sonra stok 5'e düştü

        var sonuc = await _servis.OnaylaAsync(s.Id);

        Assert.False(sonuc.Basarili);
        Assert.Contains("stok yetersiz", sonuc.Mesaj);
        Assert.Equal(SiparisDurumu.Beklemede, s.Durum);
    }

    [Fact]
    public async Task Onayla_SiparisinKendisiRiskteIkiKezSayilmaz()
    {
        // Limit 300 TL, sipariş 216 TL. Kendisi iki kez sayılsaydı 432 TL olup reddedilirdi.
        _bayi.RiskLimiti = 300;
        var s = (await SuSiparisiVer(2)).Veri!;

        var sonuc = await _servis.OnaylaAsync(s.Id);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
    }

    [Fact]
    public async Task OnaylanmisSiparis_TekrarOnaylanamaz()
    {
        var s = (await SuSiparisiVer(1)).Veri!;
        await _servis.OnaylaAsync(s.Id);

        var sonuc = await _servis.OnaylaAsync(s.Id);

        Assert.False(sonuc.Basarili);
    }

    [Fact]
    public async Task Onayla_SevkEdilmisSiparis_DurumHatasiVerir_StokHatasiDegil()
    {
        var s = (await SuSiparisiVer(10)).Veri!;
        s.DurumDegistir(SiparisDurumu.Onaylandi);
        s.DurumDegistir(SiparisDurumu.SevkEdildi);
        _su.StokDus(50);   // Sevkten sonra stok bitti; yine de hata "stok yetersiz" olmamalı

        var sonuc = await _servis.OnaylaAsync(s.Id);

        Assert.False(sonuc.Basarili);
        Assert.Contains("Sevk edildi", sonuc.Mesaj);
        Assert.DoesNotContain("stok", sonuc.Mesaj);
    }

    [Fact]
    public async Task SatisPersoneli_SiparisOnaylayamaz()
    {
        var s = (await SuSiparisiVer(1)).Veri!;
        GirisYap(KullaniciRolu.Satis);   // Satış sipariş girer ama onaylayamaz

        var sonuc = await _servis.OnaylaAsync(s.Id);

        Assert.False(sonuc.Basarili);
        Assert.Equal(SiparisDurumu.Beklemede, s.Durum);
    }

    // ---------- İPTAL ----------

    [Fact]
    public async Task BeklemedekiSiparis_IptalEdilebilir()
    {
        var s = (await SuSiparisiVer(1)).Veri!;

        var sonuc = await _servis.IptalEtAsync(s.Id);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(SiparisDurumu.Iptal, s.Durum);
    }

    [Fact]
    public async Task SevkEdilmisSiparis_IptalEdilemez()
    {
        var s = (await SuSiparisiVer(1)).Veri!;
        s.DurumDegistir(SiparisDurumu.Onaylandi);
        s.DurumDegistir(SiparisDurumu.SevkEdildi);

        var sonuc = await _servis.IptalEtAsync(s.Id);

        Assert.False(sonuc.Basarili);
        Assert.Equal(SiparisDurumu.SevkEdildi, s.Durum);
    }

    // ---------- LİSTELEME ----------

    [Fact]
    public async Task Listele_DurumaGoreFiltreler()
    {
        var s1 = (await SuSiparisiVer(1)).Veri!;
        await SuSiparisiVer(2);
        await _servis.OnaylaAsync(s1.Id);

        var sonuc = await _servis.ListeleAsync(SiparisDurumu.Beklemede);

        Assert.True(sonuc.Basarili);
        Assert.Single(sonuc.Veri!);
    }

    // ---------- BAYİYE ÖZEL FİYAT ----------

    [Fact]
    public async Task OzelFiyat_ListeFiyatiYerineKullanilir_IskontoUygulanmaz()
    {
        // Bu bayi suyu 80 TL'ye alıyor (liste 100 TL). Bayinin %10 iskontosu bu kaleme ayrıca uygulanmaz.
        var ozelFiyatlar = new SahteRepository<BayiOzelFiyat>();
        ozelFiyatlar.Kayitlar.Add(new BayiOzelFiyat { BayiId = _bayi.Id, UrunId = _su.Id, Fiyat = 80 });
        var servis = new SiparisServisi(_siparisler, _bayiler, _urunler, _cariHareketler, _faturalar,
                                        new NumaraServisi(_seriler, _saat), new IslemLogServisi(_loglar, _oturum, _saat),
                                        _oturum, _saat, ozelFiyatlar);

        var sonuc = await servis.OlusturAsync(_bayi.Id, new List<SiparisKalemGirdi> { new(_su.Id, 10) });

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var kalem = Assert.Single(sonuc.Veri!.Kalemler);
        Assert.Equal(80m, kalem.BirimFiyat);
        Assert.Equal(0m, kalem.IskontoOrani);
        Assert.Equal(800m, sonuc.Veri.AraToplam);     // 10 x 80
        Assert.Equal(960m, sonuc.Veri.GenelToplam);   // + %20 KDV
    }

    // ---------- ÖNİZLEME VE LİSTE EKRANI ----------

    [Fact]
    public async Task Onizleme_ToplamlariHesaplar_HicbirSeyKaydetmez()
    {
        var sonuc = await _servis.OnizlemeAsync(_bayi.Id, new List<SiparisKalemGirdi> { new(_su.Id, 10) });

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var o = sonuc.Veri!;
        Assert.Equal(900m, o.AraToplam);        // 10 x 100, %10 iskonto
        Assert.Equal(100m, o.IskontoTutari);
        Assert.Equal(180m, o.KdvTutari);
        Assert.Equal(1080m, o.GenelToplam);
        Assert.Null(o.RiskUyarisi);
        var kalem = Assert.Single(o.Kalemler);
        Assert.Equal("SU-05", kalem.UrunKodu);
        Assert.False(kalem.OzelFiyatli);
        Assert.Empty(_siparisler.Kayitlar);     // Kaydedilmedi
        Assert.Equal(0, _seriler.Kayitlar[0].SonNumara);   // Numara harcanmadı
    }

    [Fact]
    public async Task Onizleme_RiskAsiminiUyarir_AmaHesaplamayiGosterir()
    {
        _bayi.RiskLimiti = 500;

        var sonuc = await _servis.OnizlemeAsync(_bayi.Id, new List<SiparisKalemGirdi> { new(_su.Id, 10) });

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.NotNull(sonuc.Veri!.RiskUyarisi);
        Assert.Equal(1080m, sonuc.Veri.GenelToplam);
    }

    [Fact]
    public async Task Onizleme_PasifUrunde_HataVerir()
    {
        var sonuc = await _servis.OnizlemeAsync(_bayi.Id, new List<SiparisKalemGirdi> { new(2, 1) });

        Assert.False(sonuc.Basarili);
        Assert.Contains("satışa kapalı", sonuc.Mesaj);
    }

    [Fact]
    public async Task ListeSatirlari_BayiAdiVeFaturaNumarasiylaGelir()
    {
        var s1 = (await SuSiparisiVer(1)).Veri!;
        var s2 = (await SuSiparisiVer(2)).Veri!;
        _faturalar.Kayitlar.Add(TestYardimci.IdVer(Fatura.SiparistenOlustur(s1, "FTR2026000001", 30), 1));

        var sonuc = await _servis.ListeSatirlariAsync();

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(2, sonuc.Veri!.Count);
        Assert.Equal(s2.Id, sonuc.Veri[0].Id);                 // En yeni üstte
        Assert.Equal("Ak Ticaret", sonuc.Veri[0].Bayi);
        Assert.Null(sonuc.Veri[0].FaturaNo);
        Assert.Equal("FTR2026000001", sonuc.Veri[1].FaturaNo);
        Assert.Equal("Onay bekliyor", sonuc.Veri[1].DurumAdi);
    }

    [Fact]
    public async Task ListeSatirlari_DurumVeTarihFiltresi()
    {
        var s1 = (await SuSiparisiVer(1)).Veri!;
        await SuSiparisiVer(2);
        await _servis.OnaylaAsync(s1.Id);
        DateTime bugun = _saat.GetUtcNow().DateTime.Date;

        var onayli = await _servis.ListeSatirlariAsync(SiparisDurumu.Onaylandi, bugun, bugun);
        var dun = await _servis.ListeSatirlariAsync(null, bugun.AddDays(-1), bugun.AddDays(-1));

        Assert.Single(onayli.Veri!);
        Assert.Empty(dun.Veri!);
    }

    [Fact]
    public async Task Kalemleri_SiparisinSatirlariniVerir()
    {
        var s = (await SuSiparisiVer(3)).Veri!;

        var sonuc = await _servis.KalemleriAsync(s.Id);

        var kalem = Assert.Single(sonuc.Veri!);
        Assert.Equal(3, kalem.Miktar);
        Assert.Equal(270m, kalem.Tutar);          // 3 x 100, %10 iskonto
        Assert.Equal(324m, kalem.SatirToplam);    // + %20 KDV
    }

    [Fact]
    public async Task DepoPersoneli_SiparisListesiniGorebilir_AmaOnizlemeYapamaz()
    {
        GirisYap(KullaniciRolu.Depo);

        Assert.True((await _servis.ListeSatirlariAsync()).Basarili);
        Assert.False((await _servis.OnizlemeAsync(_bayi.Id, new List<SiparisKalemGirdi> { new(_su.Id, 1) })).Basarili);
    }

    [Fact]
    public void OzelFiyat_SifirOlamaz()
    {
        Assert.Throws<IsKuraliException>(() => new SiparisKalemi(_su, 1, 0, ozelFiyat: 0));
    }

    // ---------- DÜZENLEME ----------

    [Fact]
    public async Task Duzenleme_KalemiVeToplamiDegistirir_NumaraAyniKalir()
    {
        var siparis = (await SuSiparisiVer(2)).Veri!;

        var sonuc = await _servis.GuncelleAsync(siparis.Id, new List<SiparisKalemGirdi> { new(_su.Id, 5) }, "Miktar arttı");

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(5, Assert.Single(siparis.Kalemler).Miktar);
        Assert.Equal(540m, siparis.GenelToplam);   // 5 x 100 - %10 + %20 KDV
        Assert.Equal("SIP2026000001", siparis.SiparisNo);
        Assert.Equal("Miktar arttı", siparis.Aciklama);
    }

    [Fact]
    public async Task OnaylananSiparis_Duzenlenemez()
    {
        var siparis = (await SuSiparisiVer(2)).Veri!;
        await _servis.OnaylaAsync(siparis.Id);

        var sonuc = await _servis.GuncelleAsync(siparis.Id, new List<SiparisKalemGirdi> { new(_su.Id, 5) });

        Assert.False(sonuc.Basarili);
        Assert.Equal(2, siparis.Kalemler.Single().Miktar);
    }

    [Fact]
    public async Task Duzenleme_RiskteEskiTutarSayilmaz_LimitAsilirsaSiparisDegismez()
    {
        _bayi.RiskLimiti = 600;
        var siparis = (await SuSiparisiVer(4)).Veri!;   // 432 TL

        // 540 TL limitin altında: Eski 432 TL de sayılsaydı reddedilirdi.
        Assert.True((await _servis.GuncelleAsync(siparis.Id, new List<SiparisKalemGirdi> { new(_su.Id, 5) })).Basarili);

        // 1080 TL limiti aşar; sipariş 5 adette kalır.
        Assert.False((await _servis.GuncelleAsync(siparis.Id, new List<SiparisKalemGirdi> { new(_su.Id, 10) })).Basarili);
        Assert.Equal(5, siparis.Kalemler.Single().Miktar);
    }

    [Fact]
    public async Task Duzenleme_BosKalemListesiVeYetkisizKullanici_Reddedilir()
    {
        var siparis = (await SuSiparisiVer(2)).Veri!;
        Assert.False((await _servis.GuncelleAsync(siparis.Id, new List<SiparisKalemGirdi>())).Basarili);

        GirisYap(KullaniciRolu.Depo);
        Assert.False((await _servis.GuncelleAsync(siparis.Id, new List<SiparisKalemGirdi> { new(_su.Id, 5) })).Basarili);
        Assert.Equal(2, siparis.Kalemler.Single().Miktar);
    }
}
