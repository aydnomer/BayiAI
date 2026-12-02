using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Exceptions;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// Bir bayinin özel fiyat listesindeki satır. IndirimYuzde: Liste fiyatına göre yüzde kaç ucuz.
public record OzelFiyatSatiri(int Id, int UrunId, string UrunKodu, string UrunAd, decimal ListeFiyati, decimal OzelFiyat, decimal IndirimYuzde);

// Bayiye özel fiyatlar. Siparişte bu bayinin bu ürünü için liste fiyatı yerine özel fiyat kullanılır
// (ve özel fiyat zaten pazarlıklı olduğu için bayinin genel iskontosu o kaleme ayrıca uygulanmaz).
// Görüntüleme: BayiGoruntule. Ekleme / değiştirme / silme: BayiDuzenle.
public class OzelFiyatServisi : ServisBase
{
    private readonly IRepository<BayiOzelFiyat> _ozelFiyatlar;
    private readonly IRepository<Bayi> _bayiler;
    private readonly IRepository<Urun> _urunler;
    private readonly IslemLogServisi _log;

    public OzelFiyatServisi(IRepository<BayiOzelFiyat> ozelFiyatlar, IRepository<Bayi> bayiler, IRepository<Urun> urunler,
                            IslemLogServisi log, OturumBilgisi oturum, TimeProvider? saat = null)
        : base(oturum, saat)
    {
        _ozelFiyatlar = ozelFiyatlar;
        _bayiler = bayiler;
        _urunler = urunler;
        _log = log;
    }

    // Bayinin özel fiyat listesi, ürün koduna göre sıralı.
    public async Task<IslemSonucu<List<OzelFiyatSatiri>>> ListeleAsync(int bayiId)
    {
        if (YetkiHatasi(Yetki.BayiGoruntule) is string hata) return IslemSonucu<List<OzelFiyatSatiri>>.Hata(hata);

        var fiyatlar = await _ozelFiyatlar.ListeleAsync(x => x.BayiId == bayiId);
        var urunIdleri = fiyatlar.Select(f => f.UrunId).ToList();
        var urunler = (await _urunler.ListeleAsync(u => urunIdleri.Contains(u.Id))).ToDictionary(u => u.Id);

        var liste = fiyatlar
            .Where(f => urunler.ContainsKey(f.UrunId))   // Silinmiş ürünün fiyatı listelenmez
            .Select(f =>
            {
                var u = urunler[f.UrunId];
                decimal indirim = u.ListeFiyati > 0 ? Math.Round((1 - f.Fiyat / u.ListeFiyati) * 100, 1) : 0;
                return new OzelFiyatSatiri(f.Id, u.Id, u.UrunKodu, u.Ad, u.ListeFiyati, f.Fiyat, indirim);
            })
            .OrderBy(x => x.UrunKodu)
            .ToList();
        return IslemSonucu<List<OzelFiyatSatiri>>.Basari(liste);
    }

    // Özel fiyat ekler; bu bayi-ürün için zaten varsa fiyatını günceller.
    public async Task<IslemSonucu<BayiOzelFiyat>> KaydetAsync(int bayiId, int urunId, decimal fiyat)
    {
        if (YetkiHatasi(Yetki.BayiDuzenle) is string yetkiHatasi) return IslemSonucu<BayiOzelFiyat>.Hata(yetkiHatasi);

        var bayi = await _bayiler.GetirAsync(bayiId);
        if (bayi is null) return IslemSonucu<BayiOzelFiyat>.Hata("Bayi bulunamadı.");
        var urun = await _urunler.GetirAsync(urunId);
        if (urun is null) return IslemSonucu<BayiOzelFiyat>.Hata("Ürün seçilmeli.");

        var kayit = await _ozelFiyatlar.BulAsync(x => x.BayiId == bayiId && x.UrunId == urunId);
        bool yeni = kayit is null;
        decimal? eskiFiyat = kayit?.Fiyat;
        try
        {
            kayit ??= new BayiOzelFiyat { BayiId = bayiId, UrunId = urunId };
            kayit.Fiyat = fiyat;   // 0 veya eksiyse IsKuraliException
        }
        catch (IsKuraliException ex)
        {
            return IslemSonucu<BayiOzelFiyat>.Hata(ex.Message);
        }

        if (yeni) await _ozelFiyatlar.EkleAsync(kayit);
        else _ozelFiyatlar.Guncelle(kayit);
        await _ozelFiyatlar.KaydetAsync();

        string ozet = $"{bayi.Unvan} | {urun.UrunKodu} | {fiyat:N2} TL (liste {urun.ListeFiyati:N2})";
        await _log.YazAsync("BayiOzelFiyat", kayit.Id, yeni ? "Ekle" : "Guncelle",
                            eskiFiyat is null ? null : $"{eskiFiyat:N2} TL", ozet);

        // Liste fiyatından pahalı özel fiyat hata değil ama kullanıcı bilsin.
        string uyari = fiyat > urun.ListeFiyati ? " Dikkat: Özel fiyat liste fiyatından yüksek." : "";
        return IslemSonucu<BayiOzelFiyat>.Basari(kayit, (yeni ? "Özel fiyat eklendi." : "Özel fiyat güncellendi.") + uyari);
    }

    public async Task<IslemSonucu<bool>> SilAsync(int ozelFiyatId)
    {
        if (YetkiHatasi(Yetki.BayiDuzenle) is string yetkiHatasi) return IslemSonucu<bool>.Hata(yetkiHatasi);

        var kayit = await _ozelFiyatlar.GetirAsync(ozelFiyatId);
        if (kayit is null) return IslemSonucu<bool>.Hata("Özel fiyat bulunamadı.");

        _ozelFiyatlar.Sil(kayit);
        await _ozelFiyatlar.KaydetAsync();
        await _log.YazAsync("BayiOzelFiyat", kayit.Id, "Sil", eskiDeger: $"Bayi {kayit.BayiId} | Ürün {kayit.UrunId} | {kayit.Fiyat:N2} TL");
        return IslemSonucu<bool>.Basari(true, "Özel fiyat silindi, bu üründe artık liste fiyatı geçerli.");
    }
}
