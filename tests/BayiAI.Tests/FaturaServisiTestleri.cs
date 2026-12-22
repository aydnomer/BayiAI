using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;

namespace BayiAI.Tests;

// FaturaServisi testleri: fatura kesme kuralları ve cariye borç yazılması.
public class FaturaServisiTestleri
{
    private readonly SahteRepository<Bayi> _bayiler = new();
    private readonly SahteSiparisRepository _siparisler;
    private readonly SahteRepository<Fatura> _faturalar = new();
    private readonly SahteRepository<CariHareket> _cariHareketler = new();
    private readonly SahteRepository<FirmaAyar> _ayarlar = new();
    private readonly SahteRepository<NumaraSerisi> _seriler = new();
    private readonly SahteRepository<IslemLog> _loglar = new();
    private readonly OturumBilgisi _oturum = new();
    private readonly SabitSaat _saat = new(new DateTime(2026, 11, 29, 10, 0, 0));
    private readonly FaturaServisi _servis;

    private readonly Urun _su;

    public FaturaServisiTestleri()
    {
        _bayiler.Kayitlar.Add(TestYardimci.IdVer(new Bayi { BayiKodu = "BAY001", Unvan = "Ak Ticaret", VergiNo = "1111111111", BolgeId = 1 }, 1));
        _su = TestYardimci.IdVer(new Urun { UrunKodu = "SU-05", Ad = "Su 5 L", ListeFiyati = 100, KdvOrani = 20, KategoriId = 1 }, 1);
        _seriler.Kayitlar.Add(new NumaraSerisi { Kod = NumaraServisi.Fatura, Onek = "FTR", Yil = 2026, Uzunluk = 6 });

        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Test", KullaniciAdi = "test", Rol = KullaniciRolu.Muhasebe }, 1), _saat.GetUtcNow().DateTime);

        _siparisler = new SahteSiparisRepository(_bayiler);
        var log = new IslemLogServisi(_loglar, _oturum, _saat);
        var numara = new NumaraServisi(_seriler, _saat);
        _servis = new FaturaServisi(_siparisler, _faturalar, _cariHareketler, _ayarlar, numara, log, _oturum, _saat, _bayiler);
    }

    // Verilen duruma kadar ilerletilmiş sipariş: 2 adet su, iskontosuz. 200 TL + %20 KDV = 240 TL.
    private Siparis SiparisEkle(SiparisDurumu hedef)
    {
        var s = new Siparis { BayiId = 1, KullaniciId = 1, SiparisNo = "SIP2026000001" };
        s.KalemEkle(_su, 2, 0);   // 2 x 100 = 200 TL + %20 KDV = 240 TL

        // Hedef duruma kadar sırayla geçir: Beklemede → Onaylandi → SevkEdildi → TeslimEdildi
        var sira = new[] { SiparisDurumu.Onaylandi, SiparisDurumu.SevkEdildi, SiparisDurumu.TeslimEdildi };
        foreach (var d in sira)
        {
            if (s.Durum == hedef) break;
            s.DurumDegistir(d);
        }

        _siparisler.EkleAsync(s);
        return s;
    }

    [Fact]
    public async Task SevkEdilenSipariseFaturaKesilir_VeCariyeBorcYazilir()
    {
        var s = SiparisEkle(SiparisDurumu.SevkEdildi);

        var sonuc = await _servis.KesAsync(s.Id);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var f = sonuc.Veri!;
        Assert.Equal("FTR2026000001", f.FaturaNo);
        Assert.Equal(240m, f.GenelToplam);

        // Cariye fatura tutarı kadar borç yazıldı mı?
        var hareket = Assert.Single(_cariHareketler.Kayitlar);   // Tek kayıt olmalı, o kaydı da döndürür
        Assert.Equal(CariIslemTipi.Fatura, hareket.IslemTipi);
        Assert.Equal(240m, hareket.Borc);
        Assert.Equal(0m, hareket.Alacak);
    }

    [Fact]
    public async Task TeslimEdilenSipariseDe_FaturaKesilebilir()
    {
        var s = SiparisEkle(SiparisDurumu.TeslimEdildi);

        var sonuc = await _servis.KesAsync(s.Id);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
    }

    [Fact]
    public async Task AyarYoksa_Vade30Gun()
    {
        var s = SiparisEkle(SiparisDurumu.SevkEdildi);

        var f = (await _servis.KesAsync(s.Id)).Veri!;

        Assert.Equal(DateTime.Today.AddDays(30), f.VadeTarihi);
    }

    [Fact]
    public async Task VadeGunu_FirmaAyarindanGelir()
    {
        _ayarlar.Kayitlar.Add(new FirmaAyar { Unvan = "Bizim Firma", VarsayilanVadeGun = 45 });
        var s = SiparisEkle(SiparisDurumu.SevkEdildi);

        var f = (await _servis.KesAsync(s.Id)).Veri!;

        Assert.Equal(DateTime.Today.AddDays(45), f.VadeTarihi);
    }

    [Fact]
    public async Task AyniSipariseIkinciFatura_Kesilemez()
    {
        var s = SiparisEkle(SiparisDurumu.SevkEdildi);
        await _servis.KesAsync(s.Id);

        var ikinci = await _servis.KesAsync(s.Id);

        Assert.False(ikinci.Basarili);
        Assert.Contains("zaten fatura", ikinci.Mesaj);
        Assert.Single(_cariHareketler.Kayitlar);   // Cariye ikinci kez borç yazılmadı
    }

    [Fact]
    public async Task SevkEdilmemisSipariseFatura_Kesilemez()
    {
        var s = SiparisEkle(SiparisDurumu.Onaylandi);

        var sonuc = await _servis.KesAsync(s.Id);

        Assert.False(sonuc.Basarili);
        Assert.Empty(_faturalar.Kayitlar);
        Assert.Equal(0, _seriler.Kayitlar[0].SonNumara);   // Numara harcanmadı
    }

    [Fact]
    public async Task DepoPersoneli_FaturaKesemez()
    {
        var s = SiparisEkle(SiparisDurumu.SevkEdildi);
        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Depo", KullaniciAdi = "depo", Rol = KullaniciRolu.Depo }, 2), _saat.GetUtcNow().DateTime);

        var sonuc = await _servis.KesAsync(s.Id);

        Assert.False(sonuc.Basarili);
        Assert.Contains("yetkiniz yok", sonuc.Mesaj);
    }

    // ---------- LİSTE EKRANI ----------

    [Fact]
    public async Task ListeSatirlari_BayiAdiSiparisNoVeVadeIleGelir()
    {
        var s = SiparisEkle(SiparisDurumu.SevkEdildi);
        await _servis.KesAsync(s.Id);

        var sonuc = await _servis.ListeSatirlariAsync();

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var satir = Assert.Single(sonuc.Veri!);
        Assert.Equal("Ak Ticaret", satir.Bayi);
        Assert.Equal("SIP2026000001", satir.SiparisNo);
        Assert.Equal(240m, satir.GenelToplam);
        Assert.Equal(0, satir.GecikmeGun);   // Vade 30 gün sonra
    }

    [Fact]
    public async Task ListeSatirlari_SadeceVadesiGecenSuzulur()
    {
        var s = SiparisEkle(SiparisDurumu.SevkEdildi);
        await _servis.KesAsync(s.Id);

        var sonuc = await _servis.ListeSatirlariAsync(sadeceVadesiGecen: true);

        Assert.Empty(sonuc.Veri!);   // Yeni kesilen faturanın vadesi geçmemiş
    }

    [Fact]
    public async Task DepoPersoneli_FaturaListesiniGoremez()
    {
        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Depo", KullaniciAdi = "depo", Rol = KullaniciRolu.Depo }, 2), _saat.GetUtcNow().DateTime);

        Assert.False((await _servis.ListeSatirlariAsync()).Basarili);
    }

    [Fact]
    public async Task YazdirmaVerisi_FirmaBayiKalemVeTutarlariniVerir()
    {
        _ayarlar.Kayitlar.Add(TestYardimci.IdVer(new FirmaAyar { Unvan = "Deneme A.Ş." }, 1));
        var s = SiparisEkle(SiparisDurumu.SevkEdildi);
        var f = (await _servis.KesAsync(s.Id)).Veri!;

        var sonuc = await _servis.YazdirmaVerisiAsync(f.Id);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var v = sonuc.Veri!;
        Assert.Equal("Deneme A.Ş.", v.FirmaUnvan);
        Assert.Equal("Ak Ticaret", v.BayiUnvan);
        var kalem = Assert.Single(v.Kalemler);
        Assert.Equal(2, kalem.Miktar);
        Assert.Equal(200m, kalem.Tutar);
        Assert.Equal(240m, v.GenelToplam);
    }

    [Fact]
    public async Task FaturaIptali_CariBorcuKaldirir_VeSiparisYenidenFaturalanabilir()
    {
        var s = SiparisEkle(SiparisDurumu.SevkEdildi);
        var fatura = (await _servis.KesAsync(s.Id)).Veri!;
        // Gerçekte FaturaId'yi kayıt sırasında EF doldurur.
        _cariHareketler.Kayitlar.Single().FaturaId = fatura.Id;

        var iptal = await _servis.IptalEtAsync(fatura.Id);

        Assert.True(iptal.Basarili, iptal.Mesaj);
        Assert.Empty(await _faturalar.ListeleAsync());
        Assert.Empty(await _cariHareketler.ListeleAsync());
        Assert.False((await _servis.IptalEtAsync(fatura.Id)).Basarili);   // İkinci kez iptal edilemez

        var yeni = await _servis.KesAsync(s.Id);
        Assert.True(yeni.Basarili, yeni.Mesaj);
        Assert.Equal("FTR2026000002", yeni.Veri!.FaturaNo);
    }

    [Fact]
    public async Task FaturaIptali_YetkisizKullaniciyaKapali()
    {
        var s = SiparisEkle(SiparisDurumu.SevkEdildi);
        var fatura = (await _servis.KesAsync(s.Id)).Veri!;
        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Satış", KullaniciAdi = "satis", Rol = KullaniciRolu.Satis }, 2), _saat.GetUtcNow().DateTime);

        Assert.False((await _servis.IptalEtAsync(fatura.Id)).Basarili);
        Assert.Single(await _faturalar.ListeleAsync());
    }
}
