using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// Kâr raporunun bir satırı: Bir ürünün, bayinin veya ayın satışı, maliyeti ve kârı. Tutarlar KDV hariçtir.
// MarjYuzde: Her 100 TL satışın kaç TL'si kâr? (Kâr / Satış × 100)
public record KarSatiri(string Kod, string Ad, int Miktar, decimal Satis, decimal Maliyet)
{
    public decimal Kar => Satis - Maliyet;
    public decimal? MarjYuzde => Satis > 0 ? Math.Round(Kar * 100 / Satis, 1) : null;
}

// Kâr raporunun tamamı.
// Brüt kâr = satış − satılan malın maliyeti.   Net kâr = brüt kâr − masraflar (kira, maaş, yakıt...).
// MaliyetsizSatis: Alış fiyatı hiç girilmemiş ürünlerin satışı. Kâra KATILMAZ, ekranda uyarı olarak gösterilir;
// yoksa maliyeti 0 sayılır ve kâr olduğundan yüksek görünürdü.
public record KarRaporu(List<KarSatiri> Urunler, List<KarSatiri> Bayiler, List<KarSatiri> Aylar,
                        decimal Satis, decimal Maliyet, decimal Masraf, decimal MaliyetsizSatis, List<string> MaliyetsizUrunler)
{
    public decimal BrutKar => Satis - Maliyet;
    public decimal NetKar => BrutKar - Masraf;
}

// Kâr hesabı. Sadece OKUR, hiçbir kaydı değiştirmez.
// Yalnızca sevk edilen (veya teslim edilen) siparişler sayılır: Mal depodan çıkmadan satış gerçekleşmiş olmaz.
// İadeler hesaba katılmaz (iade kaydı siparişe değil bayinin carisine yazılıyor).
public class KarServisi : ServisBase
{
    private readonly ISiparisRepository _siparisler;
    private readonly IRepository<Bayi> _bayiler;
    private readonly IRepository<Masraf> _masraflar;

    public KarServisi(ISiparisRepository siparisler, IRepository<Bayi> bayiler, IRepository<Masraf> masraflar,
                      OturumBilgisi oturum, TimeProvider? saat = null)
        : base(oturum, saat)
    {
        _siparisler = siparisler;
        _bayiler = bayiler;
        _masraflar = masraflar;
    }

    // İki tarih arası (iki gün de dahil) kâr raporu.
    public async Task<IslemSonucu<KarRaporu>> RaporAsync(DateTime baslangic, DateTime bitis)
    {
        if (YetkiHatasi(Yetki.KarGoruntule) is string hata) return IslemSonucu<KarRaporu>.Hata(hata);
        if (bitis.Date < baslangic.Date) return IslemSonucu<KarRaporu>.Hata("Bitiş tarihi başlangıçtan önce olamaz.");

        DateTime bas = baslangic.Date, son = bitis.Date.AddDays(1);
        var kalemler = (await _siparisler.KalemleriyleListeleAsync(bas, son))
            .Where(s => s.Durum is SiparisDurumu.SevkEdildi or SiparisDurumu.TeslimEdildi)
            .SelectMany(s => s.Kalemler.Select(k => (Siparis: s, Kalem: k, Maliyet: BirimMaliyet(k))))
            .ToList();
        var bilinen = kalemler.Where(x => x.Maliyet is not null).ToList();
        var bilinmeyen = kalemler.Where(x => x.Maliyet is null).ToList();

        var bayiler = (await _bayiler.ListeleAsync()).ToDictionary(b => b.Id);
        var masraflar = await _masraflar.ListeleAsync(m => m.Tarih >= bas && m.Tarih < son);

        // Ortak toplama: Verilen kalem grubunu tek satıra indirir.
        KarSatiri Satir(string kod, string ad, IEnumerable<(Siparis Siparis, SiparisKalemi Kalem, decimal? Maliyet)> g) => new(kod, ad,
            g.Sum(x => x.Kalem.Miktar),
            g.Sum(x => x.Kalem.IskontoluTutar),
            g.Sum(x => Math.Round(x.Kalem.Miktar * x.Maliyet!.Value, 2)));

        var urunler = bilinen.GroupBy(x => x.Kalem.UrunId)
            .Select(g => Satir(g.First().Kalem.Urun?.UrunKodu ?? "", g.First().Kalem.Urun?.Ad ?? $"Ürün {g.Key}", g))
            .OrderByDescending(x => x.Kar).ToList();
        var bayiSatirlari = bilinen.GroupBy(x => x.Siparis.BayiId)
            .Select(g => Satir(bayiler.GetValueOrDefault(g.Key)?.BayiKodu ?? "", bayiler.GetValueOrDefault(g.Key)?.Unvan ?? "Silinmiş bayi", g))
            .OrderByDescending(x => x.Kar).ToList();
        var aylar = bilinen.GroupBy(x => new DateTime(x.Siparis.SiparisTarihi.Year, x.Siparis.SiparisTarihi.Month, 1))
            .OrderBy(g => g.Key)
            .Select(g => Satir(g.Key.ToString("yyyy-MM"), g.Key.ToString("MMMM yyyy", new System.Globalization.CultureInfo("tr-TR")), g))
            .ToList();

        return IslemSonucu<KarRaporu>.Basari(new KarRaporu(urunler, bayiSatirlari, aylar,
            urunler.Sum(x => x.Satis), urunler.Sum(x => x.Maliyet), masraflar.Sum(m => m.Tutar),
            bilinmeyen.Sum(x => x.Kalem.IskontoluTutar),
            bilinmeyen.Select(x => x.Kalem.Urun?.Ad ?? "").Distinct().OrderBy(x => x).ToList()));
    }

    // Satırın birim maliyeti: Sevk anında satıra yazılan maliyet. Alış fiyatı özelliğinden önceki eski siparişlerde
    // bu alan boştur; onlarda ürünün bugünkü ortalama alış fiyatı kullanılır. O da yoksa null (bilinmiyor).
    private static decimal? BirimMaliyet(SiparisKalemi k) =>
        k.BirimMaliyet ?? (k.Urun is { AlisFiyati: > 0 } u ? u.AlisFiyati : null);
}
