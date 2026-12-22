using BayiAI.Core.Enums;
using BayiAI.Core.Exceptions;

namespace BayiAI.Core.Entities;

/// <summary>
/// Bayinin sipariş başlığı. Kalemler dışarıya salt okunur verilir;
/// yeni kalem yalnızca KalemEkle ile eklenir, böylece toplamlar hep doğru kalır.
/// </summary>
public class Siparis : BelgeBase
{
    private readonly List<SiparisKalemi> _kalemler = new();

    public string SiparisNo { get; set; } = "";
    public override string BelgeNo => SiparisNo;

    public int KullaniciId { get; set; }
    public DateTime SiparisTarihi { get; set; } = DateTime.Now;
    public SiparisDurumu Durum { get; private set; } = SiparisDurumu.Beklemede;
    public string? Aciklama { get; set; }
    public decimal IskontoTutari { get; private set; }

    public IReadOnlyCollection<SiparisKalemi> Kalemler => _kalemler.AsReadOnly();

    // ozelFiyat: Bayiye özel anlaşmalı fiyat varsa liste fiyatı yerine o kullanılır.
    public void KalemEkle(Urun urun, int miktar, decimal iskontoOrani, decimal? ozelFiyat = null)
    {
        if (Durum != SiparisDurumu.Beklemede)
            throw new IsKuraliException("Yalnızca beklemedeki siparişe ürün eklenebilir.");
        if (miktar <= 0)
            throw new IsKuraliException("Miktar sıfırdan büyük olmalı.");
        if (_kalemler.Any(k => k.UrunId == urun.Id))
            throw new IsKuraliException($"'{urun.Ad}' zaten siparişte. Miktarını güncelleyin.");

        _kalemler.Add(new SiparisKalemi(urun, miktar, iskontoOrani, ozelFiyat));
        HesaplaToplam();
    }

    public void KalemCikar(int urunId)
    {
        if (Durum != SiparisDurumu.Beklemede)
            throw new IsKuraliException("Yalnızca beklemedeki siparişten ürün çıkarılabilir.");
        _kalemler.RemoveAll(k => k.UrunId == urunId);
        HesaplaToplam();
    }

    /// <summary>Beklemedeki siparişin tüm kalemlerini verilenlerle değiştirir (sipariş düzenleme).</summary>
    public void KalemleriDegistir(IEnumerable<SiparisKalemi> yeniKalemler)
    {
        if (Durum != SiparisDurumu.Beklemede)
            throw new IsKuraliException("Yalnızca beklemedeki sipariş düzenlenebilir.");

        var liste = yeniKalemler.ToList();
        if (liste.Count == 0)
            throw new IsKuraliException("Siparişte en az bir ürün olmalı.");

        _kalemler.Clear();
        foreach (var k in liste) KalemEkle(k.Urun!, k.Miktar, k.IskontoOrani, k.BirimFiyat);
    }

    public override void HesaplaToplam()
    {
        decimal brut = _kalemler.Sum(k => k.Miktar * k.BirimFiyat);
        AraToplam = _kalemler.Sum(k => k.IskontoluTutar);
        IskontoTutari = brut - AraToplam;
        KdvTutari = _kalemler.Sum(k => k.KdvTutari);
        GenelToplam = AraToplam + KdvTutari;
    }

    /// <summary>
    /// Durum geçişlerini tek yerde denetler:
    /// Beklemede -> Onaylandi -> SevkEdildi -> TeslimEdildi; Iptal yalnızca sevkten önce.
    /// </summary>
    public void DurumDegistir(SiparisDurumu yeni)
    {
        bool gecerli = (Durum, yeni) switch
        {
            (SiparisDurumu.Beklemede, SiparisDurumu.Onaylandi) => true,
            (SiparisDurumu.Onaylandi, SiparisDurumu.SevkEdildi) => true,
            (SiparisDurumu.SevkEdildi, SiparisDurumu.TeslimEdildi) => true,
            (SiparisDurumu.Beklemede, SiparisDurumu.Iptal) => true,
            (SiparisDurumu.Onaylandi, SiparisDurumu.Iptal) => true,
            _ => false
        };

        if (!gecerli)
            throw new IsKuraliException($"Sipariş '{Durum.Adi()}' durumundan '{yeni.Adi()}' durumuna geçemez.");

        Durum = yeni;
    }
}

/// <summary>
/// Sipariş ile ürün arasındaki çoka-çok ilişkinin ara tablosu.
/// BirimFiyat sipariş anındaki fiyatın kopyasıdır: ürüne sonradan zam gelse de değişmez.
/// </summary>
public class SiparisKalemi : BaseEntity
{
    private SiparisKalemi() { } // EF Core için

    public SiparisKalemi(Urun urun, int miktar, decimal iskontoOrani, decimal? ozelFiyat = null)
    {
        if (ozelFiyat is <= 0)
            throw new IsKuraliException("Özel fiyat sıfırdan büyük olmalı.");
        UrunId = urun.Id;
        Urun = urun;
        Miktar = miktar;
        BirimFiyat = ozelFiyat ?? urun.ListeFiyati;
        KdvOrani = urun.KdvOrani;
        IskontoOrani = iskontoOrani;
        SatirToplam = IskontoluTutar + KdvTutari;
        MaliyetiYaz();
    }

    public int SiparisId { get; set; }
    public Siparis? Siparis { get; set; }
    public int UrunId { get; private set; }
    public Urun? Urun { get; private set; }

    public int Miktar { get; private set; }
    public decimal BirimFiyat { get; private set; }
    public decimal IskontoOrani { get; private set; }
    public decimal KdvOrani { get; private set; }
    public decimal SatirToplam { get; private set; }

    /// <summary>
    /// Ürünün birim maliyeti (KDV hariç). Kâr hesabı buna dayanır; sonradan alış fiyatı değişse de bu satır değişmez.
    /// Alış fiyatı girilmemişse boştur.
    /// </summary>
    public decimal? BirimMaliyet { get; private set; }

    /// <summary>Ürünün o andaki ortalama alış fiyatını satıra yazar. Sipariş girilirken ve mal depodan çıkarken çağrılır.</summary>
    public void MaliyetiYaz()
    {
        if (Urun is { AlisFiyati: > 0 }) BirimMaliyet = Urun.AlisFiyati;
    }

    public decimal IskontoluTutar => Math.Round(Miktar * BirimFiyat * (1 - IskontoOrani / 100m), 2);
    public decimal KdvTutari => Math.Round(IskontoluTutar * KdvOrani / 100m, 2);
}

public class Sevkiyat : BaseEntity
{
    public int SiparisId { get; set; }
    public Siparis? Siparis { get; set; }
    public DateTime SevkTarihi { get; set; } = DateTime.Now;
    public string? AracPlaka { get; set; }
    public string? KargoFirmasi { get; set; }
    public string? TakipNo { get; set; }
    public string? Goturen { get; set; }         // Malı bayiye götüren kişi (şoför)
    public int? SevkEdenId { get; set; }         // Malı yola çıkaran kullanıcı (programdan otomatik)
    public DateTime? TeslimTarihi { get; set; }
    public int? TeslimEdenId { get; set; }       // "Teslim edildi" işlemini yapan kullanıcı (programdan otomatik)

    // Ekranda gösterilecek ad: Kişi yazılmadıysa kargo firması.
    public string? GoturenAdi => string.IsNullOrWhiteSpace(Goturen) ? KargoFirmasi : Goturen;
}
