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
// Iade: Dönemdeki iadelerin KDV hariç tutarı. Satis ve Maliyet'ten zaten düşülmüştür, ekranda bilgi olarak gösterilir.
// Brüt kâr = satış − satılan malın maliyeti.   Net kâr = brüt kâr − masraflar (kira, maaş, yakıt...).
// MaliyetsizSatis: Alış fiyatı hiç girilmemiş ürünlerin satışı. Kâra KATILMAZ, ekranda uyarı olarak gösterilir;
// yoksa maliyeti 0 sayılır ve kâr olduğundan yüksek görünürdü.
public record KarRaporu(List<KarSatiri> Urunler, List<KarSatiri> Bayiler, List<KarSatiri> Aylar,
                        decimal Satis, decimal Maliyet, decimal Masraf, decimal MaliyetsizSatis, List<string> MaliyetsizUrunler,
                        decimal Iade)
{
    public decimal BrutKar => Satis - Maliyet;
    public decimal NetKar => BrutKar - Masraf;
}

// Kâr hesabı. Sadece OKUR, hiçbir kaydı değiştirmez.
// Yalnızca sevk edilen (veya teslim edilen) siparişler sayılır: Mal depodan çıkmadan satış gerçekleşmiş olmaz.
// İadeler, iadenin yapıldığı ayda düşülür: Tutarı satıştan, geri gelen malın maliyeti de maliyetten çıkarılır (mal depoya döndü).
// Ürünsüz iade (fiyat farkı) sadece satışı düşürür.
public class KarServisi : ServisBase
{
    private readonly ISiparisRepository _siparisler;
    private readonly IRepository<Bayi> _bayiler;
    private readonly IRepository<Masraf> _masraflar;
    private readonly IRepository<CariHareket> _cariHareketler;
    private readonly IRepository<Urun> _urunler;

    public KarServisi(ISiparisRepository siparisler, IRepository<Bayi> bayiler, IRepository<Masraf> masraflar,
                      IRepository<CariHareket> cariHareketler, IRepository<Urun> urunler,
                      OturumBilgisi oturum, TimeProvider? saat = null)
        : base(oturum, saat)
    {
        _siparisler = siparisler;
        _bayiler = bayiler;
        _masraflar = masraflar;
        _cariHareketler = cariHareketler;
        _urunler = urunler;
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
        var bilinmeyen = kalemler.Where(x => x.Maliyet is null).ToList();
        var iadeler = await _cariHareketler.ListeleAsync(h => h.IslemTipi == CariIslemTipi.Iade && h.Tarih >= bas && h.Tarih < son);
        // Maliyeti bilinmeyen malın satışı kâra katılmadığı için iadesi de katılmaz.
        var maliyetsizIade = iadeler.Where(h => h.IadeUrunId is not null && h.IadeBirimMaliyet is null).ToList();

        // Satış ve iadeler aynı biçimde toplanır; iadede miktar, tutar ve maliyet eksi yazılır.
        var parcalar = kalemler.Where(x => x.Maliyet is not null)
            .Select(x => new Parca(x.Kalem.UrunId, x.Siparis.BayiId, x.Siparis.SiparisTarihi, x.Kalem.Miktar,
                                   x.Kalem.IskontoluTutar, Math.Round(x.Kalem.Miktar * x.Maliyet!.Value, 2)))
            .Concat(iadeler.Except(maliyetsizIade)
                .Select(h => new Parca(h.IadeUrunId, h.BayiId, h.Tarih, -(h.IadeMiktar ?? 0),
                                       -KdvHaric(h), -Math.Round((h.IadeMiktar ?? 0) * (h.IadeBirimMaliyet ?? 0), 2))))
            .ToList();

        var urunBilgisi = (await _urunler.ListeleAsync()).ToDictionary(u => u.Id);
        var bayiler = (await _bayiler.ListeleAsync()).ToDictionary(b => b.Id);
        var masraflar = await _masraflar.ListeleAsync(m => m.Tarih >= bas && m.Tarih < son);

        // Ortak toplama: Verilen grubu tek satıra indirir.
        KarSatiri Satir(string kod, string ad, IEnumerable<Parca> g) =>
            new(kod, ad, g.Sum(x => x.Miktar), g.Sum(x => x.Satis), g.Sum(x => x.Maliyet));

        // Hangi ürüne ait olduğu bilinmeyen fiyat farkları ayrı satırda durur: Tablonun toplamı üstteki özetle aynı çıksın.
        var urunler = parcalar.GroupBy(x => x.UrunId ?? 0)
            .Select(g => g.Key == 0 ? Satir("", "Fiyat farkı (ürünsüz iade)", g)
                : Satir(urunBilgisi.GetValueOrDefault(g.Key)?.UrunKodu ?? "", urunBilgisi.GetValueOrDefault(g.Key)?.Ad ?? $"Ürün {g.Key}", g))
            .OrderByDescending(x => x.Kar).ToList();
        var bayiSatirlari = parcalar.GroupBy(x => x.BayiId)
            .Select(g => Satir(bayiler.GetValueOrDefault(g.Key)?.BayiKodu ?? "", bayiler.GetValueOrDefault(g.Key)?.Unvan ?? "Silinmiş bayi", g))
            .OrderByDescending(x => x.Kar).ToList();
        var aylar = parcalar.GroupBy(x => new DateTime(x.Tarih.Year, x.Tarih.Month, 1))
            .OrderBy(g => g.Key)
            .Select(g => Satir(g.Key.ToString("yyyy-MM"), g.Key.ToString("MMMM yyyy", new System.Globalization.CultureInfo("tr-TR")), g))
            .ToList();

        return IslemSonucu<KarRaporu>.Basari(new KarRaporu(urunler, bayiSatirlari, aylar,
            parcalar.Sum(x => x.Satis), parcalar.Sum(x => x.Maliyet), masraflar.Sum(m => m.Tutar),
            Math.Max(0, bilinmeyen.Sum(x => x.Kalem.IskontoluTutar) - maliyetsizIade.Sum(KdvHaric)),
            bilinmeyen.Select(x => x.Kalem.Urun?.Ad ?? "").Distinct().OrderBy(x => x).ToList(),
            iadeler.Except(maliyetsizIade).Sum(KdvHaric)));
    }

    // Kâra giren tek bir satış satırı veya iade (iadede sayılar eksi).
    private sealed record Parca(int? UrunId, int BayiId, DateTime Tarih, int Miktar, decimal Satis, decimal Maliyet);

    // Yeni kayıtlarda KDV'siz tutar iade anında yazılır; yoksa genel oran (%20) varsayılır.
    private static decimal KdvHaric(CariHareket h) => h.IadeKdvHaric ?? Math.Round(h.Alacak / 1.20m, 2);

    // Satırın birim maliyeti: Sevk anında satıra yazılan maliyet. Alış fiyatı özelliğinden önceki eski siparişlerde
    // bu alan boştur; onlarda ürünün bugünkü ortalama alış fiyatı kullanılır. O da yoksa null (bilinmiyor).
    private static decimal? BirimMaliyet(SiparisKalemi k) =>
        k.BirimMaliyet ?? (k.Urun is { AlisFiyati: > 0 } u ? u.AlisFiyati : null);
}
