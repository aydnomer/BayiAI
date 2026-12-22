using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Exceptions;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// Sevkiyat işlemleri: onaylı siparişi yola çıkarma ve teslim edildi olarak kapatma.
// İş kuralları:
//  1) Sadece "Onaylandı" durumundaki sipariş sevk edilir.
//  2) Stok SEVKİYATTA düşer (sipariş ve onayda düşmez).
//  3) Bir üründe bile stok yetmiyorsa hiçbir ürünün stoğu düşmez (ya hep ya hiç).
//  4) Malı kimin götürdüğü belli olmalı: Götüren kişi veya kargo firması yazılır. Yola çıkaran ve teslimi
//     kaydeden kullanıcı otomatik yazılır.
//  5) Her stok düşüşü için StokHareket tablosuna "Çıkış" kaydı yazılır.
public class SevkiyatServisi : ServisBase
{
    private readonly ISiparisRepository _siparisler;
    private readonly IRepository<Sevkiyat> _sevkiyatlar;
    private readonly IRepository<StokHareket> _stokHareketleri;
    private readonly IslemLogServisi _log;

    public SevkiyatServisi(ISiparisRepository siparisler, IRepository<Sevkiyat> sevkiyatlar,
                           IRepository<StokHareket> stokHareketleri, IslemLogServisi log,
                           OturumBilgisi oturum, TimeProvider? saat = null)
        : base(oturum, saat)
    {
        _siparisler = siparisler;
        _sevkiyatlar = sevkiyatlar;
        _stokHareketleri = stokHareketleri;
        _log = log;
    }

    // Onaylı siparişi sevk eder. Plaka ve takip no isteğe bağlıdır.
    public async Task<IslemSonucu<Sevkiyat>> SevkEtAsync(int siparisId, string? aracPlaka = null,
                                                         string? kargoFirmasi = null, string? takipNo = null,
                                                         string? goturen = null)
    {
        if (YetkiHatasi(Yetki.Sevkiyat) is string yetkiHatasi) return IslemSonucu<Sevkiyat>.Hata(yetkiHatasi);
        if (Oturum.KullaniciId is not int kullaniciId) return IslemSonucu<Sevkiyat>.Hata("Önce giriş yapın.");
        if (string.IsNullOrWhiteSpace(goturen) && string.IsNullOrWhiteSpace(kargoFirmasi))
            return IslemSonucu<Sevkiyat>.Hata("Malı götüren kişiyi veya kargo firmasını yazın.");

        var siparis = await _siparisler.KalemleriyleGetirAsync(siparisId);
        if (siparis is null) return IslemSonucu<Sevkiyat>.Hata("Sipariş bulunamadı.");

        // ÖNEMLİ: Kontrolleri nesneyi DEĞİŞTİRMEDEN önce yapıyoruz.
        // EF Core değişen nesneleri hafızada tutar; yarım kalan bir değişiklik sonraki bir KaydetAsync'te
        // yanlışlıkla veritabanına yazılabilir. Bu yüzden önce "her şey uygun mu?" diye bakıyoruz.
        if (siparis.Durum != SiparisDurumu.Onaylandi)
            return IslemSonucu<Sevkiyat>.Hata($"Sadece onaylanmış sipariş sevk edilebilir. Siparişin durumu: {siparis.Durum.Adi()}.");

        // Önce TÜM kalemlerin stoğunu kontrol et. Biri bile yetmezse hiçbirine dokunma.
        foreach (var kalem in siparis.Kalemler)
        {
            var urun = kalem.Urun!;
            if (urun.StokMiktari < kalem.Miktar)
                return IslemSonucu<Sevkiyat>.Hata(new YetersizStokException(urun.Ad, urun.StokMiktari, kalem.Miktar).Message);
        }

        var sevkiyat = new Sevkiyat
        {
            SiparisId = siparis.Id,
            SevkTarihi = Simdi,
            AracPlaka = aracPlaka?.Trim().ToUpperInvariant(),   // "34 abc 12" → "34 ABC 12"
            KargoFirmasi = kargoFirmasi?.Trim(),
            TakipNo = takipNo?.Trim(),
            Goturen = string.IsNullOrWhiteSpace(goturen) ? null : goturen.Trim(),
            SevkEdenId = kullaniciId
        };

        try
        {
            foreach (var kalem in siparis.Kalemler)
            {
                // Stoğu Urun sınıfının kendi metodu düşer (kapsülleme).
                kalem.Urun!.StokDus(kalem.Miktar);
                // Satılan malın maliyeti, depodan çıktığı andaki ortalama alış fiyatıdır.
                kalem.MaliyetiYaz();

                // Stok hareketi: Hangi sevkiyatla, ne zaman, kim, kaç adet çıkış yaptı?
                // Sevkiyat = sevkiyat: Nesneyi bağlıyoruz; EF kaydederken SevkiyatId'yi kendisi doldurur.
                await _stokHareketleri.EkleAsync(new StokHareket
                {
                    UrunId = kalem.UrunId,
                    Tarih = Simdi,
                    HareketTipi = StokHareketTipi.Cikis,
                    Miktar = kalem.Miktar,
                    BirimMaliyet = kalem.BirimMaliyet,
                    Aciklama = $"{siparis.SiparisNo} sevkiyatı",
                    Sevkiyat = sevkiyat,
                    KullaniciId = kullaniciId
                });
            }

            // Geçiş kuralı Siparis sınıfında: Onaylandi → SevkEdildi.
            siparis.DurumDegistir(SiparisDurumu.SevkEdildi);
        }
        catch (IsKuraliException ex)
        {
            return IslemSonucu<Sevkiyat>.Hata(ex.Message);
        }

        await _sevkiyatlar.EkleAsync(sevkiyat);

        // Tüm depolar aynı DbContext'i paylaşır: Tek KaydetAsync sevkiyatı, stok hareketlerini,
        // ürün stoklarını ve sipariş durumunu birlikte yazar (transaction: ya hepsi ya hiçbiri).
        await _siparisler.KaydetAsync();
        await _log.YazAsync("Sevkiyat", sevkiyat.Id, "Ekle", yeniDeger: $"{siparis.SiparisNo} sevk edildi | {sevkiyat.Goturen} {sevkiyat.AracPlaka} {sevkiyat.KargoFirmasi} {sevkiyat.TakipNo}".Trim());

        return IslemSonucu<Sevkiyat>.Basari(sevkiyat, $"{siparis.SiparisNo} sevk edildi.");
    }

    // Sevk edilen sipariş bayiye ulaşınca çağrılır.
    public async Task<IslemSonucu<Sevkiyat>> TeslimEtAsync(int siparisId)
    {
        if (YetkiHatasi(Yetki.Sevkiyat) is string yetkiHatasi) return IslemSonucu<Sevkiyat>.Hata(yetkiHatasi);

        var siparis = await _siparisler.GetirAsync(siparisId);
        if (siparis is null) return IslemSonucu<Sevkiyat>.Hata("Sipariş bulunamadı.");

        // BulAsync: Değişiklik yapacağımız için takip edilen (tracking) kayıt getirir.
        var sevkiyat = await _sevkiyatlar.BulAsync(x => x.SiparisId == siparisId);
        if (sevkiyat is null) return IslemSonucu<Sevkiyat>.Hata("Bu siparişin sevkiyatı bulunamadı.");

        try
        {
            // Sadece SevkEdildi → TeslimEdildi olabilir; değilse hata fırlatır.
            siparis.DurumDegistir(SiparisDurumu.TeslimEdildi);
        }
        catch (IsKuraliException ex)
        {
            return IslemSonucu<Sevkiyat>.Hata(ex.Message);
        }

        sevkiyat.TeslimTarihi = Simdi;
        sevkiyat.TeslimEdenId = Oturum.KullaniciId;
        await _siparisler.KaydetAsync();
        await _log.YazAsync("Sevkiyat", sevkiyat.Id, "Teslim", yeniDeger: $"{siparis.SiparisNo} teslim edildi");
        return IslemSonucu<Sevkiyat>.Basari(sevkiyat, $"{siparis.SiparisNo} teslim edildi.");
    }
}
