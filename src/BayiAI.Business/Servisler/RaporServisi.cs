using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// Ana ekrandaki özet kutucukları.
public record AnaEkranOzeti(
    int BugunSiparisSayisi,       // Bugün girilen sipariş adedi (iptaller hariç)
    decimal BugunSiparisTutari,   // Bugün girilen siparişlerin toplamı
    int OnayBekleyen,             // Beklemede durumundaki siparişler
    int SevkBekleyen,             // Onaylanmış ama henüz sevk edilmemiş siparişler
    int KritikStokSayisi,         // Stoğu kritik seviyede veya altında olan aktif ürün sayısı
    decimal ToplamAlacak,         // Bayilerin bize toplam borcu
    decimal VadesiGecenAlacak)    // Bunun vadesi geçmiş kısmı
{
    // Aşağıdakiler sonradan eklendi. Kurucuya değil, { ... } ile atanır (eski kod bozulmasın diye).
    public decimal BugunTahsilat { get; init; }                 // Bugün yapılan tahsilatların toplamı
    public decimal StokDegeri { get; init; }                    // Aktif ürünlerin stok × liste fiyatı toplamı
    public int AktifBayiSayisi { get; init; }
    public int LimitAsanBayiSayisi { get; init; }               // Bakiyesi risk limitini aşan bayi sayısı
    public List<BayiRiskSatiri> VadesiGecenBayiler { get; init; } = new();   // En çok gecikeni en üstte
    public List<SonIslem> SonIslemler { get; init; } = new();              // En yenisi en üstte
}

// Ana ekrandaki "Son işlemler" listesinin bir satırı.
public record SonIslem(DateTime Tarih, string Bayi, string Islem, decimal Tutar);

// "En çok satan ürünler" raporunun bir satırı.
public record UrunSatisOzeti(string UrunKodu, string UrunAd, int Miktar, decimal Tutar);

// Bayi risk raporunun bir satırı. DolulukYuzde: Bakiye, risk limitinin yüzde kaçı? (Limit yoksa null.)
public record BayiRiskSatiri(int BayiId, string Unvan, decimal Bakiye, decimal VadesiGecen, decimal RiskLimiti, decimal? DolulukYuzde);

// Stok durum raporunun bir satırı. KritikMi: Stok, kritik seviyede veya altında mı?
public record UrunStokSatiri(string UrunKodu, string UrunAd, string Birim, int StokMiktari, int KritikStok,
                             decimal ListeFiyati = 0, decimal KdvOrani = 0, decimal? AlisFiyati = null)
{
    public bool KritikMi => StokMiktari <= KritikStok;
}

// Aylık satış grafiği için: Ay (1-12) ve o ayın sipariş toplamı.
public record AylikSatis(int Ay, decimal Tutar);

// Raporlar. Tüm metotlar sadece OKUR, hiçbir kaydı değiştirmez.
public class RaporServisi : ServisBase
{
    private readonly ISiparisRepository _siparisler;
    private readonly IRepository<Urun> _urunler;
    private readonly IRepository<Bayi> _bayiler;
    private readonly IRepository<Fatura> _faturalar;
    private readonly IRepository<CariHareket> _cariHareketler;

    public RaporServisi(ISiparisRepository siparisler, IRepository<Urun> urunler, IRepository<Bayi> bayiler,
                        IRepository<Fatura> faturalar, IRepository<CariHareket> cariHareketler,
                        OturumBilgisi oturum, TimeProvider? saat = null)
        : base(oturum, saat)
    {
        _siparisler = siparisler;
        _urunler = urunler;
        _bayiler = bayiler;
        _faturalar = faturalar;
        _cariHareketler = cariHareketler;
    }

    // Ana ekran özeti. Giriş yapan herkes görebilir (ana ekran herkese açık).
    public async Task<IslemSonucu<AnaEkranOzeti>> AnaEkranOzetiAsync()
    {
        if (!Oturum.GirisYapildiMi) return IslemSonucu<AnaEkranOzeti>.Hata("Önce giriş yapın.");

        DateTime bugun = Simdi.Date;
        DateTime yarin = bugun.AddDays(1);

        var bugunkuler = await _siparisler.ListeleAsync(x => x.SiparisTarihi >= bugun && x.SiparisTarihi < yarin &&
                                                            x.Durum != SiparisDurumu.Iptal);
        var bekleyenler = await _siparisler.ListeleAsync(x => x.Durum == SiparisDurumu.Beklemede || x.Durum == SiparisDurumu.Onaylandi);
        var aktifUrunler = await _urunler.ListeleAsync(x => x.AktifMi);
        var kritikler = aktifUrunler.Where(x => x.StokMiktari <= x.KritikStok).ToList();
        var bayiler = await _bayiler.ListeleAsync();
        var hareketler = await _cariHareketler.ListeleAsync();

        // Bayi bazında bakiye ve vadesi geçen tutar (aşağıdaki ortak metot).
        var riskler = await BayiRiskHesaplaAsync();
        var unvanlar = bayiler.ToDictionary(b => b.Id, b => b.Unvan);   // BayiId → Unvan

        var ozet = new AnaEkranOzeti(
            BugunSiparisSayisi: bugunkuler.Count,
            BugunSiparisTutari: bugunkuler.Sum(x => x.GenelToplam),
            OnayBekleyen: bekleyenler.Count(x => x.Durum == SiparisDurumu.Beklemede),
            SevkBekleyen: bekleyenler.Count(x => x.Durum == SiparisDurumu.Onaylandi),
            KritikStokSayisi: kritikler.Count,
            // Math.Max(x, 0): Eksi bakiye (avans) toplam alacağı azaltmasın.
            ToplamAlacak: riskler.Sum(x => Math.Max(x.Bakiye, 0)),
            VadesiGecenAlacak: riskler.Sum(x => x.VadesiGecen))
        {
            BugunTahsilat = hareketler
                .Where(x => x.IslemTipi == CariIslemTipi.Tahsilat && x.Tarih >= bugun && x.Tarih < yarin)
                .Sum(x => x.Alacak),
            StokDegeri = aktifUrunler.Sum(x => x.StokMiktari * x.ListeFiyati),
            AktifBayiSayisi = bayiler.Count(x => x.AktifMi),
            LimitAsanBayiSayisi = riskler.Count(x => x.RiskLimiti > 0 && x.Bakiye > x.RiskLimiti),
            VadesiGecenBayiler = riskler.Where(x => x.VadesiGecen > 0)
                                        .OrderByDescending(x => x.VadesiGecen).Take(10).ToList(),
            // Son 10 cari hareket. Aynı andakiler için Id sırası (sonra kaydedilen üstte).
            SonIslemler = hareketler.OrderByDescending(x => x.Tarih).ThenByDescending(x => x.Id).Take(10)
                .Select(x => new SonIslem(x.Tarih, unvanlar.GetValueOrDefault(x.BayiId, $"Bayi {x.BayiId}"),
                                          IslemAdi(x.IslemTipi), x.Borc > 0 ? x.Borc : x.Alacak))
                .ToList()
        };

        return IslemSonucu<AnaEkranOzeti>.Basari(ozet);
    }

    // Ekranda görünecek Türkçe işlem adı.
    private static string IslemAdi(CariIslemTipi tip) => tip switch
    {
        CariIslemTipi.Fatura => "Fatura",
        CariIslemTipi.Tahsilat => "Tahsilat",
        CariIslemTipi.Iade => "İade",
        CariIslemTipi.Duzeltme => "Düzeltme",
        _ => tip.ToString()
    };

    // İki tarih arasında (iki gün de dahil) en çok satılan ürünler. Miktara göre sıralı.
    public async Task<IslemSonucu<List<UrunSatisOzeti>>> EnCokSatanUrunlerAsync(DateTime baslangic, DateTime bitis, int adet = 5)
    {
        if (YetkiHatasi(Yetki.Raporlar) is string hata) return IslemSonucu<List<UrunSatisOzeti>>.Hata(hata);

        var siparisler = await _siparisler.KalemleriyleListeleAsync(baslangic.Date, bitis.Date.AddDays(1));

        // SelectMany: Her siparişin kalem listesini tek düz listede birleştirir (sipariş → kalemler).
        // GroupBy: Aynı ürünün kalemlerini bir araya toplar. SQL'deki GROUP BY UrunId gibi.
        var liste = siparisler
            .Where(s => s.Durum != SiparisDurumu.Iptal)
            .SelectMany(s => s.Kalemler)
            .GroupBy(k => k.UrunId)
            .Select(g => new UrunSatisOzeti(
                g.First().Urun?.UrunKodu ?? "",
                g.First().Urun?.Ad ?? $"Ürün {g.Key}",
                g.Sum(k => k.Miktar),
                g.Sum(k => k.IskontoluTutar)))       // KDV hariç, iskontolu satış tutarı
            .OrderByDescending(x => x.Miktar)
            .Take(adet)                              // SQL'deki TOP 5
            .ToList();

        return IslemSonucu<List<UrunSatisOzeti>>.Basari(liste);
    }

    // Stok durum raporu: Aktif ürünler, stoğu en çok olan en üstte (eşitse ürün koduna göre).
    public async Task<IslemSonucu<List<UrunStokSatiri>>> StokDurumuAsync()
    {
        if (YetkiHatasi(Yetki.Raporlar) is string hata) return IslemSonucu<List<UrunStokSatiri>>.Hata(hata);

        // Alış fiyatı sadece kârı görebilen kullanıcıya verilir; diğerlerinde boş kalır.
        bool alisGorur = YetkiHatasi(Yetki.KarGoruntule) is null;
        var urunler = await _urunler.ListeleAsync(x => x.AktifMi);
        var liste = urunler
            .OrderByDescending(x => x.StokMiktari)
            .ThenBy(x => x.UrunKodu)
            .Select(x => new UrunStokSatiri(x.UrunKodu, x.Ad, x.Birim, x.StokMiktari, x.KritikStok, x.ListeFiyati, x.KdvOrani,
                                              alisGorur && x.AlisFiyati > 0 ? x.AlisFiyati : null))
            .ToList();

        return IslemSonucu<List<UrunStokSatiri>>.Basari(liste);
    }

    // Seçilen yılın 12 ayının sipariş toplamları (grafik için). Sipariş olmayan ay 0 gelir.
    public async Task<IslemSonucu<List<AylikSatis>>> AylikSatisAsync(int yil)
    {
        if (YetkiHatasi(Yetki.Raporlar) is string hata) return IslemSonucu<List<AylikSatis>>.Hata(hata);

        var bas = new DateTime(yil, 1, 1);
        var son = bas.AddYears(1);
        var siparisler = await _siparisler.ListeleAsync(x => x.SiparisTarihi >= bas && x.SiparisTarihi < son &&
                                                            x.Durum != SiparisDurumu.Iptal);

        // Enumerable.Range(1, 12): 1'den 12'ye sayılar. Her ay için o ayın toplamını hesapla.
        var liste = Enumerable.Range(1, 12)
            .Select(ay => new AylikSatis(ay, siparisler.Where(s => s.SiparisTarihi.Month == ay).Sum(s => s.GenelToplam)))
            .ToList();

        return IslemSonucu<List<AylikSatis>>.Basari(liste);
    }

    // Bayi risk raporu: Bakiyesi en yüksek bayi en üstte.
    public async Task<IslemSonucu<List<BayiRiskSatiri>>> BayiRiskListesiAsync()
    {
        if (YetkiHatasi(Yetki.Raporlar) is string hata) return IslemSonucu<List<BayiRiskSatiri>>.Hata(hata);
        var liste = await BayiRiskHesaplaAsync();
        return IslemSonucu<List<BayiRiskSatiri>>.Basari(liste.OrderByDescending(x => x.Bakiye).ToList());
    }

    // Her bayinin bakiyesi ve vadesi geçmiş borcu.
    //
    // VADESİ GEÇEN NASIL HESAPLANIR? (FIFO: İlk giren ilk çıkar)
    // Bayinin yaptığı ödemeler (tahsilat + iade) EN ESKİ faturadan başlayarak kapatılır.
    // Örnek: 1000 TL (vadesi geçmiş) ve 500 TL (vadesi gelmemiş) iki fatura, 700 TL ödeme var.
    //   → 700 TL ilk faturaya sayılır, ilk faturadan 300 TL kalır ve vadesi geçtiği için "vadesi geçen" olur.
    //   → İkinci fatura hiç ödenmemiş ama vadesi gelmediği için gecikmiş sayılmaz.
    private async Task<List<BayiRiskSatiri>> BayiRiskHesaplaAsync()
    {
        DateTime bugun = Simdi.Date;

        var bayiler = await _bayiler.ListeleAsync();
        var hareketler = await _cariHareketler.ListeleAsync();
        var faturalar = await _faturalar.ListeleAsync();

        var sonuc = new List<BayiRiskSatiri>();
        foreach (var bayi in bayiler)
        {
            var bayiHareketleri = hareketler.Where(x => x.BayiId == bayi.Id).ToList();
            decimal bakiye = bayiHareketleri.Sum(x => x.Borc - x.Alacak);

            // Bayinin ödediği toplam: Ödemeler ve iadeler (alacak tarafı).
            decimal odenecekHavuz = bayiHareketleri.Sum(x => x.Alacak);
            decimal vadesiGecen = 0;

            // Faturaları vadesine göre en eskiden yeniye sırala, ödemeyi sırayla dağıt.
            foreach (var f in faturalar.Where(x => x.BayiId == bayi.Id).OrderBy(x => x.VadeTarihi))
            {
                // Bu faturaya ne kadar ödeme düşüyor? Havuzda kalan veya faturanın tamamı, hangisi küçükse.
                decimal odenen = Math.Min(odenecekHavuz, f.GenelToplam);
                odenecekHavuz -= odenen;
                decimal kalan = f.GenelToplam - odenen;

                if (kalan > 0 && f.VadeTarihi.Date < bugun)
                    vadesiGecen += kalan;
            }

            // Yüzde: Bakiye / limit × 100, 1 ondalığa yuvarlı. Limit 0 ise (limitsiz) hesaplanmaz.
            decimal? doluluk = bayi.RiskLimiti > 0 ? Math.Round(bakiye / bayi.RiskLimiti * 100, 1) : null;

            sonuc.Add(new BayiRiskSatiri(bayi.Id, bayi.Unvan, bakiye, vadesiGecen, bayi.RiskLimiti, doluluk));
        }
        return sonuc;
    }
}
