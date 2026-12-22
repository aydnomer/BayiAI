using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// Bir ürünün stok hareketi. Degisim: Girişte +, çıkışta -, sayımda fark.
// Kisi: Girişte malı teslim eden, çıkışta malı götüren. Kaydeden: İşlemi programda yapan kullanıcı.
// BirimMaliyet sadece maliyeti görme yetkisi olana dolu gelir.
public record StokHareketSatiri(DateTime Tarih, string Islem, int Degisim, string? Kisi, string Kaydeden,
                                string? Aciklama, decimal? BirimMaliyet);

// Stok hareketlerini "kim getirdi, kim götürdü, kim kaydetti" bilgisiyle listeler. Sadece okur.
public class StokHareketServisi : ServisBase
{
    private readonly IRepository<StokHareket> _hareketler;
    private readonly IRepository<Sevkiyat> _sevkiyatlar;
    private readonly IRepository<Kullanici> _kullanicilar;

    public StokHareketServisi(IRepository<StokHareket> hareketler, IRepository<Sevkiyat> sevkiyatlar,
                              IRepository<Kullanici> kullanicilar, OturumBilgisi oturum, TimeProvider? saat = null)
        : base(oturum, saat)
    {
        _hareketler = hareketler;
        _sevkiyatlar = sevkiyatlar;
        _kullanicilar = kullanicilar;
    }

    // En yeni hareket en üstte.
    public async Task<IslemSonucu<List<StokHareketSatiri>>> UrunHareketleriAsync(int urunId)
    {
        if (YetkiHatasi(Yetki.UrunGoruntule) is string hata) return IslemSonucu<List<StokHareketSatiri>>.Hata(hata);

        var hareketler = await _hareketler.ListeleAsync(x => x.UrunId == urunId);
        var sevkiyatIdleri = hareketler.Where(x => x.SevkiyatId != null).Select(x => x.SevkiyatId!.Value).Distinct().ToList();
        var sevkiyatlar = (await _sevkiyatlar.ListeleAsync(x => sevkiyatIdleri.Contains(x.Id))).ToDictionary(x => x.Id);
        var adlar = (await _kullanicilar.ListeleAsync()).ToDictionary(x => x.Id, x => x.AdSoyad);
        bool maliyetGorur = Oturum.YetkiVarMi(Yetki.KarGoruntule);

        var liste = hareketler
            .OrderByDescending(x => x.Tarih).ThenByDescending(x => x.Id)
            .Select(x => new StokHareketSatiri(
                x.Tarih,
                x.HareketTipi switch { StokHareketTipi.Giris => "Giriş", StokHareketTipi.Cikis => "Çıkış", _ => "Sayım" },
                x.HareketTipi == StokHareketTipi.Cikis ? -x.Miktar : x.Miktar,
                x.SevkiyatId is int id ? sevkiyatlar.GetValueOrDefault(id)?.GoturenAdi : x.TeslimEden,
                adlar.GetValueOrDefault(x.KullaniciId, $"Kullanıcı {x.KullaniciId}"),
                x.Aciklama,
                maliyetGorur ? x.BirimMaliyet : null))
            .ToList();
        return IslemSonucu<List<StokHareketSatiri>>.Basari(liste);
    }
}
