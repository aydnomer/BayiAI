using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Interfaces;

namespace BayiAI.Tests;

// RaporServisi testleri: ana ekran özeti, en çok satanlar, aylık satış, vadesi geçen alacak (FIFO).
public class RaporServisiTestleri
{
    private readonly SahteRepository<Bayi> _bayiler = new();
    private readonly SahteSiparisRepository _siparisler;
    private readonly SahteRepository<Urun> _urunler = new();
    private readonly SahteRepository<Fatura> _faturalar = new();
    private readonly SahteRepository<CariHareket> _cariHareketler = new();
    private readonly OturumBilgisi _oturum = new();

    // Fatura sınıfı vade tarihini gerçek bugüne göre hesapladığı için sahte saati de bugüne kuruyoruz.
    private readonly SabitSaat _saat = new(DateTime.Today.AddHours(10));
    private readonly RaporServisi _servis;

    private readonly Bayi _bayi;
    private readonly Urun _su;    // 100 TL, KDV %20 → adedi 120 TL
    private readonly Urun _cay;   // 200 TL, KDV %20 → adedi 240 TL

    public RaporServisiTestleri()
    {
        _bayi = TestYardimci.IdVer(new Bayi { BayiKodu = "BAY001", Unvan = "Ak Ticaret", VergiNo = "1111111111", BolgeId = 1, RiskLimiti = 2000 }, 1);
        _bayiler.Kayitlar.Add(_bayi);

        _su = TestYardimci.IdVer(new Urun { UrunKodu = "SU-05", Ad = "Su 5 L", ListeFiyati = 100, KdvOrani = 20, KategoriId = 1, KritikStok = 10 }, 1);
        _su.StokGir(50);   // Kritik değil
        _cay = TestYardimci.IdVer(new Urun { UrunKodu = "CAY-1", Ad = "Çay 1 kg", ListeFiyati = 200, KdvOrani = 20, KategoriId = 1, KritikStok = 5 }, 2);
        _cay.StokGir(3);   // Kritik (3 ≤ 5)
        var pasif = TestYardimci.IdVer(new Urun { UrunKodu = "ESKI", Ad = "Eski", ListeFiyati = 10, KategoriId = 1, KritikStok = 5, AktifMi = false }, 3);
        _urunler.Kayitlar.AddRange(new[] { _su, _cay, pasif });   // Pasif ürün stoğu 0 ama sayılmamalı

        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Test", KullaniciAdi = "test", Rol = KullaniciRolu.Admin }, 1), _saat.GetUtcNow().DateTime);

        _siparisler = new SahteSiparisRepository(_bayiler);
        _servis = new RaporServisi(_siparisler, _urunler, _bayiler, _faturalar, _cariHareketler, _oturum, _saat);
    }

    // Belirli tarihte, belirli durumda sipariş ekler.
    private Siparis SiparisEkle(DateTime tarih, SiparisDurumu durum, params (Urun urun, int miktar)[] kalemler)
    {
        var s = new Siparis { BayiId = 1, KullaniciId = 1, SiparisNo = "SIP", SiparisTarihi = tarih };
        foreach (var (urun, miktar) in kalemler) s.KalemEkle(urun, miktar, 0);

        if (durum == SiparisDurumu.Iptal) s.DurumDegistir(SiparisDurumu.Iptal);
        else
        {
            // Hedef duruma kadar sırayla ilerlet.
            foreach (var d in new[] { SiparisDurumu.Onaylandi, SiparisDurumu.SevkEdildi, SiparisDurumu.TeslimEdildi })
            {
                if (s.Durum == durum) break;
                s.DurumDegistir(d);
            }
        }
        _siparisler.EkleAsync(s);
        return s;
    }

    // Sevk edilmiş siparişten fatura keser ve cariye borç yazar. vadeGun eksi verilirse vadesi geçmiş olur.
    private void FaturaKes(int suAdedi, int vadeGun)
    {
        var s = SiparisEkle(DateTime.Today.AddDays(-40), SiparisDurumu.SevkEdildi, (_su, suAdedi));
        var f = Fatura.SiparistenOlustur(s, "FTR", vadeGun);
        _faturalar.EkleAsync(f);
        _cariHareketler.EkleAsync(new FaturaIslemi(f).HareketOlustur());
    }

    [Fact]
    public async Task AnaEkranOzeti_SayilarDogru()
    {
        var bugun = DateTime.Today.AddHours(9);
        SiparisEkle(bugun, SiparisDurumu.Beklemede, (_su, 2));        // Bugün, 240 TL, onay bekliyor
        SiparisEkle(bugun, SiparisDurumu.Onaylandi, (_cay, 1));       // Bugün, 240 TL, sevk bekliyor
        SiparisEkle(bugun, SiparisDurumu.Iptal, (_su, 50));           // Bugün ama iptal: sayılmaz
        SiparisEkle(bugun.AddDays(-1), SiparisDurumu.Beklemede, (_su, 1));   // Dün: bugünküne girmez, onay bekleyene girer

        var o = (await _servis.AnaEkranOzetiAsync()).Veri!;

        Assert.Equal(2, o.BugunSiparisSayisi);
        Assert.Equal(480m, o.BugunSiparisTutari);
        Assert.Equal(2, o.OnayBekleyen);
        Assert.Equal(1, o.SevkBekleyen);
        Assert.Equal(1, o.KritikStokSayisi);   // Sadece çay (pasif ürün sayılmadı)
    }

    [Fact]
    public async Task EnCokSatanlar_MiktaraGoreSiraliVeIptallerHaric()
    {
        var gun = new DateTime(2026, 11, 10);
        SiparisEkle(gun, SiparisDurumu.Onaylandi, (_su, 10), (_cay, 3));
        SiparisEkle(gun, SiparisDurumu.Beklemede, (_su, 5));
        SiparisEkle(gun, SiparisDurumu.Iptal, (_cay, 100));                    // İptal: sayılmaz
        SiparisEkle(new DateTime(2026, 10, 1), SiparisDurumu.Onaylandi, (_cay, 100));   // Aralık dışı

        var liste = (await _servis.EnCokSatanUrunlerAsync(new DateTime(2026, 11, 1), new DateTime(2026, 11, 30))).Veri!;

        Assert.Equal(2, liste.Count);
        Assert.Equal("SU-05", liste[0].UrunKodu);
        Assert.Equal(15, liste[0].Miktar);
        Assert.Equal(1500m, liste[0].Tutar);   // 15 x 100 (KDV hariç)
        Assert.Equal(3, liste[1].Miktar);
    }

    [Fact]
    public async Task AylikSatis_12AyDoner_BosAylarSifir()
    {
        SiparisEkle(new DateTime(2026, 1, 15), SiparisDurumu.Onaylandi, (_su, 1));   // 120 TL
        SiparisEkle(new DateTime(2026, 1, 20), SiparisDurumu.Onaylandi, (_su, 1));   // 120 TL
        SiparisEkle(new DateTime(2026, 3, 5), SiparisDurumu.Onaylandi, (_cay, 1));   // 240 TL
        SiparisEkle(new DateTime(2025, 1, 5), SiparisDurumu.Onaylandi, (_cay, 9));   // Başka yıl

        var liste = (await _servis.AylikSatisAsync(2026)).Veri!;

        Assert.Equal(12, liste.Count);
        Assert.Equal(240m, liste[0].Tutar);   // Ocak
        Assert.Equal(0m, liste[1].Tutar);     // Şubat
        Assert.Equal(240m, liste[2].Tutar);   // Mart
    }

    [Fact]
    public async Task VadesiGecen_OdemeEnEskiFaturadanDusulur()
    {
        FaturaKes(suAdedi: 10, vadeGun: -10);   // 1200 TL, vadesi 10 gün önce geçti
        FaturaKes(suAdedi: 5, vadeGun: 30);     // 600 TL, vadesi gelmedi
        await _cariHareketler.EkleAsync(new CariHareket(1, CariIslemTipi.Tahsilat, borc: 0, alacak: 700));

        var satir = Assert.Single((await _servis.BayiRiskListesiAsync()).Veri!);

        Assert.Equal(1100m, satir.Bakiye);        // 1200 + 600 - 700
        Assert.Equal(500m, satir.VadesiGecen);    // İlk faturadan kalan 1200 - 700
        Assert.Equal(55.0m, satir.DolulukYuzde);  // 1100 / 2000 x 100
    }

    [Fact]
    public async Task TamOdenmisFatura_VadesiGecmisSayilmaz()
    {
        FaturaKes(suAdedi: 10, vadeGun: -10);   // 1200 TL, vadesi geçmiş
        await _cariHareketler.EkleAsync(new CariHareket(1, CariIslemTipi.Tahsilat, borc: 0, alacak: 1200));

        var o = (await _servis.AnaEkranOzetiAsync()).Veri!;

        Assert.Equal(0m, o.ToplamAlacak);
        Assert.Equal(0m, o.VadesiGecenAlacak);
    }

    [Fact]
    public async Task DepoPersoneli_RaporGoremez()
    {
        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Depo", KullaniciAdi = "depo", Rol = KullaniciRolu.Depo }, 2), _saat.GetUtcNow().DateTime);

        var sonuc = await _servis.BayiRiskListesiAsync();
        var anaEkran = await _servis.AnaEkranOzetiAsync();

        Assert.False(sonuc.Basarili);
        Assert.True(anaEkran.Basarili);   // Ana ekran özeti herkese açık
    }

    [Fact]
    public async Task AnaEkranOzeti_TahsilatStokDegeriVeLimitAsimi()
    {
        FaturaKes(suAdedi: 20, vadeGun: -5);   // 20 × 120 = 2400 TL borç, vadesi geçmiş. Limit 2000 → aşıldı.
        _cariHareketler.EkleAsync(new CariHareket(1, CariIslemTipi.Tahsilat, 0, 300, tarih: DateTime.Today));            // Bugün
        _cariHareketler.EkleAsync(new CariHareket(1, CariIslemTipi.Tahsilat, 0, 100, tarih: DateTime.Today.AddDays(-3))); // Bugün değil

        var o = (await _servis.AnaEkranOzetiAsync()).Veri!;

        Assert.Equal(300m, o.BugunTahsilat);
        Assert.Equal(50 * 100m + 3 * 200m, o.StokDegeri);   // Pasif ürün sayılmaz
        Assert.Equal(1, o.AktifBayiSayisi);
        Assert.Equal(0, o.LimitAsanBayiSayisi);             // 2400 - 400 = 2000: limite eşit, aşmadı
        Assert.Single(o.VadesiGecenBayiler);
        Assert.Equal(3, o.SonIslemler.Count);
        Assert.True(o.SonIslemler[0].Tarih >= o.SonIslemler[1].Tarih);   // En yenisi üstte
        Assert.Equal("Ak Ticaret", o.SonIslemler[0].Bayi);
    }

    [Fact]
    public async Task AnaEkranOzeti_LimitAsanBayiSayilir()
    {
        FaturaKes(suAdedi: 20, vadeGun: 30);   // 2400 TL > 2000 TL limit

        var o = (await _servis.AnaEkranOzetiAsync()).Veri!;

        Assert.Equal(1, o.LimitAsanBayiSayisi);
        Assert.Empty(o.VadesiGecenBayiler);    // Vadesi gelmedi
    }
}
