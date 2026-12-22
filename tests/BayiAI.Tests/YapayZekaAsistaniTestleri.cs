using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Business.YapayZeka;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Interfaces;

namespace BayiAI.Tests;

// SAHTE YAPAY ZEKA: İnternete çıkmaz. Kendisine ne sorulduğunu kaydeder, hazır bir cevap döner.
// İstenirse hata da fırlatır (internet yok senaryosu için).
public class SahteYapayZeka : IYapayZekaServisi
{
    public string Cevap { get; set; } = "Sahte cevap";
    public Exception? FirlatilacakHata { get; set; }
    public string SonKaynak { get; set; } = "Sahte";
    public int SoruSayisi { get; private set; }
    public string? SonTalimat { get; private set; }
    public string? SonMesaj { get; private set; }

    public Task<string> SorAsync(string sistemTalimati, string kullaniciMesaji, CancellationToken iptal = default)
    {
        SoruSayisi++;
        SonTalimat = sistemTalimati;
        SonMesaj = kullaniciMesaji;
        if (FirlatilacakHata != null) throw FirlatilacakHata;
        return Task.FromResult(Cevap);
    }

    // Sesi yazıya çevirme: Gelen sesi kaydeder, hazır metni döner.
    public string SesMetni { get; set; } = "Bu ay en çok hangi ürün sattı?";
    public byte[]? SonSes { get; private set; }
    public int SesSayisi { get; private set; }

    public Task<string> SesiYaziyaCevirAsync(byte[] ses, string mimeType = "audio/wav", CancellationToken iptal = default)
    {
        SesSayisi++;
        SonSes = ses;
        if (FirlatilacakHata != null) throw FirlatilacakHata;
        return Task.FromResult(SesMetni);
    }
}

// YapayZekaAsistani testleri. Gerçek Gemini yerine sahte yapay zeka kullanılır: Testler internetsiz ve ücretsiz çalışır.
public class YapayZekaAsistaniTestleri
{
    private readonly SahteRepository<Bayi> _bayiler = new();
    private readonly SahteSiparisRepository _siparisler;
    private readonly SahteRepository<Urun> _urunler = new();
    private readonly SahteRepository<Fatura> _faturalar = new();
    private readonly SahteRepository<CariHareket> _cariHareketler = new();
    private readonly SahteRepository<AiIslem> _aiIslemleri = new();
    private readonly SahteRepository<Bolge> _bolgeler = new();
    private readonly SahteRepository<Tahsilat> _tahsilatlar = new();
    private readonly SahteRepository<Masraf> _masraflar = new();
    private readonly OturumBilgisi _oturum = new();
    private readonly SabitSaat _saat = new(new DateTime(2026, 11, 30, 10, 0, 0));
    private readonly SahteYapayZeka _ai = new();
    private readonly YapayZekaAsistani _asistan;

    private readonly Bayi _bayi;
    private readonly Urun _su;
    private readonly Urun _cay;

    public YapayZekaAsistaniTestleri()
    {
        _bayi = TestYardimci.IdVer(new Bayi { BayiKodu = "BAY001", Unvan = "Ak Ticaret", VergiNo = "1111111111", BolgeId = 1, RiskLimiti = 2000 }, 1);
        _bayiler.Kayitlar.Add(_bayi);

        _su = TestYardimci.IdVer(new Urun { UrunKodu = "SU-05", Ad = "Su 5 L", ListeFiyati = 100, KdvOrani = 20, KategoriId = 1 }, 1);
        _su.StokGir(50);
        _cay = TestYardimci.IdVer(new Urun { UrunKodu = "CAY-1", Ad = "Çay 1 kg", ListeFiyati = 200, KdvOrani = 20, KategoriId = 1 }, 2);
        _urunler.Kayitlar.AddRange(new[] { _su, _cay });

        GirisYap(KullaniciRolu.Satis);

        _siparisler = new SahteSiparisRepository(_bayiler);
        var rapor = new RaporServisi(_siparisler, _urunler, _bayiler, _faturalar, _cariHareketler, _oturum, _saat);
        _asistan = new YapayZekaAsistani(_ai, rapor, _siparisler, _bayiler, _aiIslemleri, _bolgeler, _tahsilatlar, _masraflar,
                                         new KarServisi(_siparisler, _bayiler, _masraflar, new SahteRepository<CariHareket>(), _urunler, _oturum, _saat), _oturum, _saat);
    }

    private void GirisYap(KullaniciRolu rol) =>
        _oturum.Baslat(TestYardimci.IdVer(new Kullanici { AdSoyad = "Test", KullaniciAdi = "test", Rol = rol }, 5), _saat.GetUtcNow().DateTime);

    // Bayiye sipariş ekler. iptal: true ise sipariş iptal edilmiş olur.
    private void SiparisEkle(DateTime tarih, Urun urun, int miktar, bool iptal = false)
    {
        var s = new Siparis { BayiId = _bayi.Id, KullaniciId = 5, SiparisNo = "SIP", SiparisTarihi = tarih };
        s.KalemEkle(urun, miktar, 0);
        if (iptal) s.DurumDegistir(SiparisDurumu.Iptal);
        _siparisler.EkleAsync(s);
    }

    // ---------- RİSK YORUMU ----------

    [Fact]
    public async Task RiskYorumu_BayiVerileriniGonderir_CevabiDondurur()
    {
        _ai.Cevap = "Borcu yok.";
        SiparisEkle(new DateTime(2026, 11, 10), _su, 10);   // 10 × 120 TL = 1.200 TL

        var sonuc = await _asistan.RiskYorumuAsync(_bayi.Id);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        // Seviye programdan, yorum yapay zekadan gelir.
        Assert.StartsWith("Risk seviyesi: Düşük", sonuc.Veri);
        Assert.EndsWith("Yapay zekâ yorumu:\nBorcu yok.", sonuc.Veri);
        // Yapay zekaya giden metinde bayi adı, risk limiti ve kasım ayının toplamı olmalı.
        Assert.Contains("Ak Ticaret", _ai.SonMesaj);
        Assert.Contains("2.000,00 TL", _ai.SonMesaj);
        Assert.Contains("1 sipariş, 1.200,00 TL", _ai.SonMesaj);
    }

    [Fact]
    public async Task RiskYorumu_AiIslemTablosunaKaydedilir()
    {
        _ai.Cevap = "Yorum";

        await _asistan.RiskYorumuAsync(_bayi.Id);

        var kayit = Assert.Single(_aiIslemleri.Kayitlar);
        Assert.Equal(AiIslemTipi.RiskYorumu, kayit.IslemTipi);
        Assert.Equal(5, kayit.KullaniciId);
        Assert.Equal("Yorum", kayit.Cikti);
        Assert.NotNull(kayit.SureMs);
        Assert.Contains("Ak Ticaret", kayit.Girdi);
    }

    [Fact]
    public async Task InternetYoksa_AnlasilirHataDoner_HataDaKaydedilir()
    {
        _ai.FirlatilacakHata = new HttpRequestException("bağlantı yok");

        var sonuc = await _asistan.RiskYorumuAsync(_bayi.Id);

        Assert.False(sonuc.Basarili);
        Assert.Contains("İnternet", sonuc.Mesaj);
        Assert.StartsWith("HATA:", Assert.Single(_aiIslemleri.Kayitlar).Cikti);
    }

    [Fact]
    public async Task ApiAnahtariHatasi_KullaniciyaAynenGosterilir()
    {
        _ai.FirlatilacakHata = new InvalidOperationException("Yapay zeka API anahtarı geçersiz.");

        var sonuc = await _asistan.RiskYorumuAsync(_bayi.Id);

        Assert.False(sonuc.Basarili);
        Assert.Equal("Yapay zeka API anahtarı geçersiz.", sonuc.Mesaj);
    }

    [Fact]
    public async Task DepoKullanicisi_YapayZekaKullanamaz()
    {
        GirisYap(KullaniciRolu.Depo);

        var sonuc = await _asistan.RiskYorumuAsync(_bayi.Id);

        Assert.False(sonuc.Basarili);
        Assert.Equal(0, _ai.SoruSayisi);
    }

    [Fact]
    public async Task OlmayanBayi_IcinYapayZekayaSorulmaz()
    {
        var sonuc = await _asistan.RiskYorumuAsync(999);

        Assert.False(sonuc.Basarili);
        Assert.Equal(0, _ai.SoruSayisi);
    }

    // Seviye yapay zekaya bırakılmaz; kural sınırlarını tek tek deniyoruz.
    [Theory]
    [InlineData(0, 10, "Düşük")]
    [InlineData(100, 10, "Orta")]
    [InlineData(0, 50, "Orta")]
    [InlineData(100, 50, "Yüksek")]
    [InlineData(0, 80, "Yüksek")]
    public void RiskSeviyesi_KuralaGoreHesaplanir(int vadesiGecen, int doluluk, string beklenen) =>
        Assert.Equal(beklenen, YapayZekaAsistani.RiskSeviyesi(vadesiGecen, doluluk));

    [Fact]
    public void RiskSeviyesi_LimitsizBayide_SadeceVadeyeBakar()
    {
        Assert.Equal("Düşük", YapayZekaAsistani.RiskSeviyesi(0, null));
        Assert.Equal("Orta", YapayZekaAsistani.RiskSeviyesi(100, null));
    }

    [Fact]
    public async Task RiskYorumu_HesaplananSeviyeyiGonderir()
    {
        await _asistan.RiskYorumuAsync(_bayi.Id);

        Assert.Contains("Programın hesapladığı risk seviyesi: Düşük", _ai.SonMesaj);
    }

    // ---------- SİPARİŞ TAHMİNİ ----------

    [Theory]
    [InlineData(new[] { 10, 20, 30 }, 24)]        // (10 + 40 + 90) / 6 = 23,3 → yukarı
    [InlineData(new[] { 99, 10, 20, 30 }, 24)]    // Sadece son 3 ay sayılır
    [InlineData(new[] { 0, 0, 0 }, 0)]
    [InlineData(new int[0], 0)]
    public void TahminHesapla_SonUcAyinAgirlikliOrtalamasi(int[] aylar, int beklenen) =>
        Assert.Equal(beklenen, YapayZekaAsistani.TahminHesapla(aylar));

    [Fact]
    public async Task SiparisTahmini_HesaplananOneriyiVeStokUyarisiniGonderir()
    {
        SiparisEkle(new DateTime(2026, 11, 5), _su, 120);   // 120 × 3 / 6 = 60, depoda 50 var

        var sonuc = await _asistan.SiparisTahminiAsync(_bayi.Id);

        Assert.Contains("Hesaplanan öneri: 60 (stok yetersiz)", _ai.SonMesaj);
        Assert.Contains("SU-05 Su 5 L: 60", sonuc.Veri);   // Ekrandaki satırı program yazar
    }

    [Fact]
    public async Task SiparisTahmini_UrunMiktarlariniVeStoguGonderir()
    {
        SiparisEkle(new DateTime(2026, 10, 5), _su, 8);
        SiparisEkle(new DateTime(2026, 11, 5), _su, 12);

        var sonuc = await _asistan.SiparisTahminiAsync(_bayi.Id);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Contains("SU-05", _ai.SonMesaj);
        Assert.Contains("Depo stoğu: 50", _ai.SonMesaj);
        Assert.Equal(AiIslemTipi.SiparisTahmini, Assert.Single(_aiIslemleri.Kayitlar).IslemTipi);
    }

    [Fact]
    public async Task SiparisTahmini_IptalSiparisleriVeEskiSiparisleriSaymaz()
    {
        SiparisEkle(new DateTime(2026, 11, 5), _su, 12);
        SiparisEkle(new DateTime(2026, 11, 6), _cay, 3, iptal: true);   // İptal: sayılmaz
        SiparisEkle(new DateTime(2026, 1, 6), _cay, 4);                 // 6 aydan eski: sayılmaz

        await _asistan.SiparisTahminiAsync(_bayi.Id);

        Assert.DoesNotContain("CAY-1", _ai.SonMesaj);
    }

    [Fact]
    public async Task SiparisGecmisiYoksa_YapayZekayaSorulmaz()
    {
        var sonuc = await _asistan.SiparisTahminiAsync(_bayi.Id);

        Assert.False(sonuc.Basarili);
        Assert.Equal(0, _ai.SoruSayisi);
        Assert.Empty(_aiIslemleri.Kayitlar);
    }

    // ---------- SERBEST SORU ----------

    [Fact]
    public async Task SoruSor_SoruVeOzetVerilerGonderilir()
    {
        _ai.Cevap = "Bu ay en çok Su 5 L sattı.";
        SiparisEkle(new DateTime(2026, 11, 10), _su, 10);

        var sonuc = await _asistan.SoruSorAsync("  Bu ay en çok hangi ürün sattı?  ");

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal("Bu ay en çok Su 5 L sattı.", sonuc.Veri);
        Assert.Contains("KULLANICININ SORUSU: Bu ay en çok hangi ürün sattı?", _ai.SonMesaj);
        Assert.Contains("SU-05 Su 5 L: 10 adet", _ai.SonMesaj);
        Assert.Contains("Ak Ticaret", _ai.SonMesaj);
        Assert.Equal(AiIslemTipi.DogalDilSorgu, Assert.Single(_aiIslemleri.Kayitlar).IslemTipi);
    }

    // Ürün fiyatı herkese, alış fiyatı sadece kârı görebilene gider.
    [Theory]
    [InlineData(KullaniciRolu.Satis, false)]
    [InlineData(KullaniciRolu.Muhasebe, true)]
    [InlineData(KullaniciRolu.Admin, true)]
    public async Task SoruSor_ListeFiyatiGider_AlisFiyatiYetkiyeBagli(KullaniciRolu rol, bool alisGider)
    {
        _su.AlisFiyatiBelirle(63.25m);
        GirisYap(rol);

        var sonuc = await _asistan.SoruSorAsync("10 tane su kaç lira eder?");

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Contains("liste fiyatı: 100,00 TL + %20 KDV", _ai.SonMesaj);
        Assert.Equal(alisGider, _ai.SonMesaj!.Contains("63,25"));
        Assert.Equal(!alisGider, _ai.SonMesaj!.Contains("YETKİ SINIRI: Bu kullanıcı kâr"));
    }

    // Yerel modelin cevabı uyarıyla gösterilir; Gemini cevabına uyarı eklenmez.
    [Theory]
    [InlineData("Yerel model (Ollama) (neden: Gemini - zamanında cevap vermedi.)", true)]
    [InlineData("Gemini", false)]
    public async Task SoruSor_YerelModelCevabinaUyariEklenir(string kaynak, bool uyari)
    {
        _ai.SonKaynak = kaynak;
        var sonuc = await _asistan.SoruSorAsync("ne önerirsin?");
        Assert.Equal(uyari, sonuc.Veri!.Contains(YapayZekaAsistani.YerelModelUyarisi));
    }

    // "En büyük şirket hangisi?" sorusunun cevabı: bayi ciroları yüksekten düşüğe sıralı, iptaller hariç gider.
    [Fact]
    public async Task SoruSor_BayiCirolariSiraliGonderilir()
    {
        _bolgeler.Kayitlar.Add(TestYardimci.IdVer(new Bolge { Ad = "Ege" }, 1));
        _bayiler.Kayitlar.Add(TestYardimci.IdVer(new Bayi { BayiKodu = "BAY002", Unvan = "Büyük Gıda", VergiNo = "2222222222", BolgeId = 1 }, 2));
        SiparisEkle(new DateTime(2026, 11, 10), _su, 10);             // Ak Ticaret: 1.200 TL
        SiparisEkle(new DateTime(2026, 11, 11), _su, 500, iptal: true);
        var s = new Siparis { BayiId = 2, KullaniciId = 5, SiparisNo = "SIP-2", SiparisTarihi = new DateTime(2026, 3, 5) };
        s.KalemEkle(_su, 30, 0);                                      // Büyük Gıda: 3.600 TL
        await _siparisler.EkleAsync(s);

        await _asistan.SoruSorAsync("bizle çalışan şirketlerin arasında en büyük şirket hangisi?");

        string mesaj = _ai.SonMesaj!;
        Assert.Contains("1. Büyük Gıda | bölge: Ege | ciro: 3.600,00 TL (payı %75)", mesaj);
        Assert.Contains("2. Ak Ticaret | bölge: Ege | ciro: 1.200,00 TL (payı %25)", mesaj);
        Assert.Contains("- Ege: 4.800,00 TL, 2 bayi", mesaj);
        Assert.Contains("En büyük", _ai.SonTalimat);
        Assert.Contains("ÖNERİ SORUSU", _ai.SonTalimat);           // Öneri istenince "veri yok" diye reddetmesin
    }

    // Devam sorusu: Önceki konuşma gider, önceki cevapta adı geçen bayinin ayrıntısı eklenir.
    [Fact]
    public async Task SoruSor_DevamSorusunda_GecmisVeBayiAyrintisiGonderilir()
    {
        SiparisEkle(new DateTime(2026, 11, 10), _su, 10);

        await _asistan.SoruSorAsync("Peki en son ne aldı?", [new SoruCevap("En büyük bayimiz?", "Ak Ticaret, 1.200 TL")]);
        Assert.Contains("Asistan: Ak Ticaret, 1.200 TL", _ai.SonMesaj!);
        Assert.Contains("BAYİ AYRINTISI: Ak Ticaret (BAY001)", _ai.SonMesaj!);

        await _asistan.SoruSorAsync("Ticaret nasıl gidiyor?");          // Unvandaki genel kelime tek başına eşleşmesin
        Assert.DoesNotContain("BAYİ AYRINTISI", _ai.SonMesaj!);

        _bayi.Unvan = "Yıldız Gıda Ltd. Şti.";
        await _asistan.SoruSorAsync("Peki en son ne aldı?", [new SoruCevap("En büyük bayimiz?", "Yıldız'ın cirosu en yüksek.")]);
        Assert.Contains("BAYİ AYRINTISI: Yıldız Gıda Ltd. Şti. (BAY001)", _ai.SonMesaj!);
    }

    // Tahsilat ve masraf rakamları yalnızca bu ekranları görebilen role gider.
    [Theory]
    [InlineData(KullaniciRolu.Satis, false)]
    [InlineData(KullaniciRolu.Muhasebe, true)]
    [InlineData(KullaniciRolu.Admin, true)]
    public async Task SoruSor_MasraflarYetkiyeGoreGonderilir(KullaniciRolu rol, bool gider)
    {
        GirisYap(rol);
        _masraflar.Kayitlar.Add(new Masraf { Tarih = new DateTime(2026, 11, 5), Kategori = "Kira", Tutar = 7500 });
        _masraflar.Kayitlar.Add(new Masraf { Tarih = new DateTime(2026, 9, 5), Kategori = "Yakıt", Tutar = 9000 });

        await _asistan.SoruSorAsync("Bu ay ne kadar masraf yaptık?");

        string mesaj = _ai.SonMesaj!.ReplaceLineEndings("\n");
        // Eylül'deki yakıt bu ayın listesine karışmaz, sadece 12 aylık toplamda görünür.
        Assert.Equal(gider, mesaj.Contains("Bu ay (Kas 2026) neye harcadık, çoktan aza (toplam 7.500,00 TL):\n- Kira: 7.500,00 TL\nSon 12 ayın"));
        Assert.Equal(gider, mesaj.Contains("Yakıt: 9.000,00 TL"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("    ")]
    public async Task BosSoru_YapayZekayaGonderilmez(string soru)
    {
        var sonuc = await _asistan.SoruSorAsync(soru);

        Assert.False(sonuc.Basarili);
        Assert.Equal(0, _ai.SoruSayisi);
    }

    [Fact]
    public async Task CokUzunSoru_Reddedilir()
    {
        var sonuc = await _asistan.SoruSorAsync(new string('a', YapayZekaAsistani.MaksSoruUzunlugu + 1));

        Assert.False(sonuc.Basarili);
        Assert.Equal(0, _ai.SoruSayisi);
    }

    [Fact]
    public async Task DepoKullanicisi_SoruSoramaz()
    {
        GirisYap(KullaniciRolu.Depo);

        var sonuc = await _asistan.SoruSorAsync("Kaç siparişimiz var?");

        Assert.False(sonuc.Basarili);
        Assert.Equal(0, _ai.SoruSayisi);
    }

    // ---------- STOK VERİSİ VE MARKDOWN TEMİZLİĞİ ----------

    [Fact]
    public async Task SoruSor_StokListesiCoktanAzaSiraliGonderilir()
    {
        // Su: 50 adet (kurucuda), Çay: 0 adet. Bir ürün daha: 120 adet, kritik seviye 10.
        var seker = TestYardimci.IdVer(new Urun { UrunKodu = "SEK-1", Ad = "Şeker 1 kg", ListeFiyati = 50, KdvOrani = 20, KategoriId = 1, KritikStok = 10 }, 3);
        seker.StokGir(120);
        _urunler.Kayitlar.Add(seker);
        // Pasif ürün listeye girmemeli.
        var pasif = TestYardimci.IdVer(new Urun { UrunKodu = "ESKI-1", Ad = "Eski ürün", KategoriId = 1, AktifMi = false }, 4);
        pasif.StokGir(999);
        _urunler.Kayitlar.Add(pasif);

        var sonuc = await _asistan.SoruSorAsync("Ürünleri stok sayısıyla çoktan aza sırala");

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        string mesaj = _ai.SonMesaj!;
        Assert.Contains("- SEK-1 Şeker 1 kg: 120 Adet (kritik seviye 10)", mesaj);
        Assert.Contains("- SU-05 Su 5 L: 50 Adet", mesaj);
        Assert.Contains("- CAY-1 Çay 1 kg: 0 Adet", mesaj);
        Assert.DoesNotContain("ESKI-1", mesaj);
        Assert.Contains("Aktif ürün sayısı: 3", mesaj);

        // Sıralama: Şeker (120) → Su (50) → Çay (0)
        int seker_ = mesaj.IndexOf("SEK-1"), su = mesaj.IndexOf("SU-05 Su 5 L: 50"), cay = mesaj.IndexOf("CAY-1 Çay 1 kg: 0");
        Assert.True(seker_ < su && su < cay, "Stok listesi çoktan aza sıralı olmalı.");

        // Çay (0 ≤ 0) kritik başlığının altında da görünmeli.
        string kritikBolum = mesaj[mesaj.IndexOf("Kritik stok seviyesinde")..];
        Assert.Contains("CAY-1", kritikBolum);
        Assert.DoesNotContain("SEK-1", kritikBolum);

        Assert.Contains("Markdown", _ai.SonTalimat);
    }

    [Fact]
    public async Task SoruSor_CokUrunVarsa_IlkVeSonUrunlerGonderilir()
    {
        _urunler.Kayitlar.Clear();
        for (int i = 1; i <= 60; i++)
        {
            var u = TestYardimci.IdVer(new Urun { UrunKodu = $"U{i:000}", Ad = $"Ürün {i}", KategoriId = 1 }, i);
            u.StokGir(i * 10);   // U060 en çok, U001 en az
            _urunler.Kayitlar.Add(u);
        }

        await _asistan.SoruSorAsync("Stoklar nasıl?");

        string mesaj = _ai.SonMesaj!;
        Assert.Contains("U060", mesaj);          // En çok stoklu
        Assert.Contains("U021", mesaj);          // 40. sıradaki
        Assert.DoesNotContain("U020 ", mesaj);   // Aradaki ürünler gönderilmez
        Assert.Contains("U010", mesaj);          // En az stoklu 10'un en üstü
        Assert.Contains("U001", mesaj);
        Assert.Contains("toplam 60 ürün", mesaj);
    }

    [Fact]
    public async Task Cevaptaki_KalinIsaretleri_Temizlenir()
    {
        _ai.Cevap = "Stok için **Stok Durum Raporu**'nu inceleyin.";

        var sonuc = await _asistan.SoruSorAsync("Stok?");

        Assert.Equal("Stok için Stok Durum Raporu'nu inceleyin.", sonuc.Veri);
    }

    [Theory]
    [InlineData("**Kalın** metin", "Kalın metin")]
    [InlineData("## Başlık\nSatır", "Başlık\nSatır")]
    [InlineData("5 * 3 = 15", "5 * 3 = 15")]
    [InlineData("URUN_01 kodu", "URUN_01 kodu")]
    [InlineData("", "")]
    public void MarkdownTemizle_BeklenenSonucuVerir(string girdi, string beklenen)
    {
        Assert.Equal(beklenen, YapayZekaMetni.MarkdownTemizle(girdi));
    }

    // ---------- SESLİ SORU ----------

    // 44 baytlık WAV başlığı + verilen kadar ses baytı.
    private static byte[] SahteWav(int sesBayti = 32000) => new byte[44 + sesBayti];

    [Fact]
    public async Task SesiYaziyaCevir_MetinDoner_YapayZekayaSesGider()
    {
        _ai.SesMetni = "  **Bu ay** en çok hangi ürün sattı?  ";
        var wav = SahteWav();

        var sonuc = await _asistan.SesiYaziyaCevirAsync(wav, TimeSpan.FromSeconds(3));

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal("Bu ay en çok hangi ürün sattı?", sonuc.Veri);
        Assert.Same(wav, _ai.SonSes);
        Assert.Equal(0, _ai.SoruSayisi);              // Otomatik soru SORULMAZ
        // Yazıya çevirme kaydedilir: Girdi olarak sesin kendisi değil, süresi ve boyutu.
        var kayit = Assert.Single(_aiIslemleri.Kayitlar);
        Assert.Equal(AiIslemTipi.SesiYaziyaCevirme, kayit.IslemTipi);
        Assert.Contains("Ses kaydı", kayit.Girdi);
    }

    [Fact]
    public async Task BaglantiKurulamazsa_InternetMesaji_TeknikAyrintiKayda()
    {
        _ai.FirlatilacakHata = new HttpRequestException(HttpRequestError.ConnectionError, "No such host",
                                                        new System.Net.Sockets.SocketException(10061));

        var sonuc = await _asistan.SoruSorAsync("Stok?");

        Assert.False(sonuc.Basarili);
        Assert.Contains("İnternet", sonuc.Mesaj);
        var kayit = Assert.Single(_aiIslemleri.Kayitlar);
        Assert.Contains("Teknik:", kayit.Cikti);
        Assert.Contains("ConnectionError", kayit.Cikti);
        Assert.Contains("SocketException", kayit.Cikti);   // İç hata da kayıtta
    }

    [Fact]
    public async Task SunucuBaglantiyiKeserse_InternetDenmez_DogruNedenSoylenir()
    {
        _ai.FirlatilacakHata = new HttpRequestException(HttpRequestError.ResponseEnded, "The response ended prematurely.");

        var sonuc = await _asistan.SesiYaziyaCevirAsync(SahteWav(), TimeSpan.FromSeconds(3));

        Assert.False(sonuc.Basarili);
        Assert.Contains("beklenmedik", sonuc.Mesaj);
        Assert.DoesNotContain("İnternet", sonuc.Mesaj);
        var kayit = Assert.Single(_aiIslemleri.Kayitlar);
        Assert.Equal(AiIslemTipi.SesiYaziyaCevirme, kayit.IslemTipi);
        Assert.Contains("ResponseEnded", kayit.Cikti);
    }

    [Fact]
    public async Task SesiYaziyaCevir_BosSes_YapayZekayaGitmez()
    {
        var sonuc = await _asistan.SesiYaziyaCevirAsync(new byte[44], TimeSpan.FromSeconds(3));

        Assert.False(sonuc.Basarili);
        Assert.Contains("boş", sonuc.Mesaj);
        Assert.Equal(0, _ai.SesSayisi);
    }

    [Fact]
    public async Task SesiYaziyaCevir_YetkisizKullanici_Reddedilir()
    {
        GirisYap(KullaniciRolu.Depo);

        var sonuc = await _asistan.SesiYaziyaCevirAsync(SahteWav(), TimeSpan.FromSeconds(3));

        Assert.False(sonuc.Basarili);
        Assert.Equal(0, _ai.SesSayisi);
    }

    [Fact]
    public async Task SesiYaziyaCevir_YapayZekaHatasi_AnlasilirMesajDoner()
    {
        _ai.FirlatilacakHata = new InvalidOperationException("Yapay zeka şu an çok yoğun. Lütfen biraz sonra tekrar deneyin.");

        var sonuc = await _asistan.SesiYaziyaCevirAsync(SahteWav(), TimeSpan.FromSeconds(3));

        Assert.False(sonuc.Basarili);
        Assert.Contains("çok yoğun", sonuc.Mesaj);
    }

    [Fact]
    public async Task SesiYaziyaCevir_BosMetinGelirse_HataVerir()
    {
        _ai.SesMetni = "   ";

        var sonuc = await _asistan.SesiYaziyaCevirAsync(SahteWav(), TimeSpan.FromSeconds(3));

        Assert.False(sonuc.Basarili);
    }

    [Fact]
    public async Task SesiYaziyaCevir_UzunMetin_SoruSinirinaKesilir()
    {
        _ai.SesMetni = new string('a', YapayZekaAsistani.MaksSoruUzunlugu + 50);

        var sonuc = await _asistan.SesiYaziyaCevirAsync(SahteWav(), TimeSpan.FromSeconds(3));

        Assert.Equal(YapayZekaAsistani.MaksSoruUzunlugu, sonuc.Veri!.Length);
    }

    [Fact]
    public void SesKurallari_GecerliKayit_HataYok()
    {
        Assert.Null(SesKurallari.Dogrula(SahteWav(), TimeSpan.FromSeconds(5)));
        Assert.Null(SesKurallari.Dogrula(SahteWav(), TimeSpan.FromSeconds(30)));   // Tam sınır
    }

    [Fact]
    public void SesKurallari_HataliKayitlar_Reddedilir()
    {
        Assert.NotNull(SesKurallari.Dogrula(null, TimeSpan.FromSeconds(5)));                       // Kayıt yok
        Assert.NotNull(SesKurallari.Dogrula(new byte[44], TimeSpan.FromSeconds(5)));               // Sadece başlık
        Assert.NotNull(SesKurallari.Dogrula(SahteWav(), TimeSpan.FromMilliseconds(200)));          // Çok kısa
        Assert.Contains("30 saniye", SesKurallari.Dogrula(SahteWav(), TimeSpan.FromSeconds(45)));  // Çok uzun
        Assert.Contains("çok büyük", SesKurallari.Dogrula(SahteWav(SesKurallari.MaksBoyutBayt), TimeSpan.FromSeconds(10)));
    }
}
