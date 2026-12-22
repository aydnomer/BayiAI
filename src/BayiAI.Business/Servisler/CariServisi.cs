using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Exceptions;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// Cari ekstrenin bir satırı. Bakiye: O satırdan sonraki yürüyen bakiye (önceki bakiye + borç - alacak).
public record CariEkstreSatiri(DateTime Tarih, CariIslemTipi IslemTipi, string? Aciklama, decimal Borc, decimal Alacak, decimal Bakiye);

// Cari ekstre: Dönem başı devir + dönem içindeki satırlar + dönem sonu bakiye.
// Devir: Başlangıç tarihinden ÖNCEKİ tüm hareketlerin bakiyesi (önceki dönemden kalan borç).
public record CariEkstre(string BayiUnvan, DateTime Baslangic, DateTime Bitis, decimal Devir,
                         List<CariEkstreSatiri> Satirlar, decimal ToplamBorc, decimal ToplamAlacak, decimal SonBakiye);

// İade penceresindeki ürün seçeneği. Kalan: Bayiye sevk edilen adet - daha önce iade edilen adet.
public record IadeUrunu(int UrunId, string Ad, string Birim, int Kalan);

// Bayi borç-alacak (cari) işlemleri: bakiye, ekstre, iade.
// Bakiye işareti: Artı (+) = bayi bize borçlu. Eksi (-) = bayi fazla ödemiş (avans).
public class CariServisi : ServisBase
{
    private readonly IRepository<CariHareket> _cariHareketler;
    private readonly IRepository<Bayi> _bayiler;
    private readonly IslemLogServisi _log;
    // Ürünlü iade için (isteğe bağlı; sadece parasal işlem yapan testlerde verilmez).
    private readonly ISiparisRepository? _siparisler;
    private readonly IRepository<Urun>? _urunler;
    private readonly IRepository<StokHareket>? _stokHareketleri;

    public CariServisi(IRepository<CariHareket> cariHareketler, IRepository<Bayi> bayiler, IslemLogServisi log,
                       OturumBilgisi oturum, TimeProvider? saat = null, ISiparisRepository? siparisler = null,
                       IRepository<Urun>? urunler = null, IRepository<StokHareket>? stokHareketleri = null)
        : base(oturum, saat)
    {
        _cariHareketler = cariHareketler;
        _bayiler = bayiler;
        _log = log;
        _siparisler = siparisler;
        _urunler = urunler;
        _stokHareketleri = stokHareketleri;
    }

    // Bayinin güncel bakiyesi.
    public async Task<IslemSonucu<decimal>> BakiyeAsync(int bayiId)
    {
        if (YetkiHatasi(Yetki.CariGoruntule) is string hata) return IslemSonucu<decimal>.Hata(hata);

        var hareketler = await _cariHareketler.ListeleAsync(x => x.BayiId == bayiId);
        return IslemSonucu<decimal>.Basari(hareketler.Sum(x => x.Borc - x.Alacak));
    }

    // Tüm bayilerin bakiyesi tek sorguda: BayiId → bakiye. (Bayi listesindeki "Açık Bakiye" kolonu için.)
    // Hiç hareketi olmayan bayi sözlükte yer almaz; ekranda 0 kabul edilir.
    public async Task<IslemSonucu<Dictionary<int, decimal>>> TumBakiyelerAsync()
    {
        if (YetkiHatasi(Yetki.CariGoruntule) is string hata) return IslemSonucu<Dictionary<int, decimal>>.Hata(hata);

        var hareketler = await _cariHareketler.ListeleAsync();
        var bakiyeler = hareketler
            .GroupBy(x => x.BayiId)                                   // SQL: GROUP BY BayiId
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Borc - x.Alacak));
        return IslemSonucu<Dictionary<int, decimal>>.Basari(bakiyeler);
    }

    // Cari ekstre: İki tarih arası (iki gün de dahil) hareketler, yürüyen bakiyeyle.
    public async Task<IslemSonucu<CariEkstre>> EkstreAsync(int bayiId, DateTime baslangic, DateTime bitis)
    {
        if (YetkiHatasi(Yetki.CariGoruntule) is string hata) return IslemSonucu<CariEkstre>.Hata(hata);
        if (bitis.Date < baslangic.Date) return IslemSonucu<CariEkstre>.Hata("Bitiş tarihi başlangıçtan önce olamaz.");

        var bayi = await _bayiler.GetirAsync(bayiId);
        if (bayi is null) return IslemSonucu<CariEkstre>.Hata("Bayi bulunamadı.");

        // .Date: Saati atar (29.11.2026 14:35 → 29.11.2026 00:00).
        // Bitiş gününün tamamını almak için "ertesi günün başından küçük" diyoruz (SQL'deki BETWEEN tuzağının çözümü).
        DateTime bas = baslangic.Date;
        DateTime sonrakiGun = bitis.Date.AddDays(1);

        var hepsi = await _cariHareketler.ListeleAsync(x => x.BayiId == bayiId && x.Tarih < sonrakiGun);

        // Devir: Başlangıçtan önceki hareketlerin bakiyesi.
        decimal devir = hepsi.Where(x => x.Tarih < bas).Sum(x => x.Borc - x.Alacak);

        // Dönem içi hareketler, tarih sırasıyla. Aynı saniyedekiler için Id sırası (önce kaydedilen önce).
        var donem = hepsi.Where(x => x.Tarih >= bas).OrderBy(x => x.Tarih).ThenBy(x => x.Id).ToList();

        // Yürüyen bakiye: Devirden başla, her satırda borcu ekle, alacağı çıkar.
        decimal bakiye = devir;
        var satirlar = new List<CariEkstreSatiri>();
        foreach (var h in donem)
        {
            bakiye += h.Borc - h.Alacak;
            satirlar.Add(new CariEkstreSatiri(h.Tarih, h.IslemTipi, h.Aciklama, h.Borc, h.Alacak, bakiye));
        }

        var ekstre = new CariEkstre(bayi.Unvan, bas, bitis.Date, devir, satirlar,
                                    donem.Sum(x => x.Borc), donem.Sum(x => x.Alacak), bakiye);
        return IslemSonucu<CariEkstre>.Basari(ekstre);
    }

    // Stok hareketinin açıklaması bununla başlar: "İade BAY001". Bayinin daha önce ne kadar iade ettiğini
    // bulurken de aynı metni ararız.
    private static string IadeOneki(Bayi bayi) => $"İade {bayi.BayiKodu}";

    // Bayinin iade edebileceği ürünler: Kendisine sevk edilmiş ve henüz iade edilmemiş olanlar.
    public async Task<IslemSonucu<List<IadeUrunu>>> IadeEdilebilirUrunlerAsync(int bayiId)
    {
        if (YetkiHatasi(Yetki.Fatura) is string yetkiHatasi) return IslemSonucu<List<IadeUrunu>>.Hata(yetkiHatasi);
        if (_siparisler is null || _stokHareketleri is null) return IslemSonucu<List<IadeUrunu>>.Basari(new());

        var bayi = await _bayiler.GetirAsync(bayiId);
        if (bayi is null) return IslemSonucu<List<IadeUrunu>>.Hata("Bayi bulunamadı.");

        // Mal bayiye sevkiyatla ulaşır: Sadece sevk veya teslim edilmiş siparişlerin kalemleri sayılır.
        var kalemler = (await _siparisler.KalemleriyleListeleAsync(new DateTime(2000, 1, 1), Simdi.AddDays(1)))
            .Where(s => s.BayiId == bayiId && (s.Durum is SiparisDurumu.SevkEdildi or SiparisDurumu.TeslimEdildi))
            .SelectMany(s => s.Kalemler);

        string onek = IadeOneki(bayi) + ":";
        var iadeler = await _stokHareketleri.ListeleAsync(x => x.HareketTipi == StokHareketTipi.Giris &&
                                                               x.Aciklama != null && x.Aciklama.StartsWith(onek));

        var liste = kalemler
            .GroupBy(k => k.UrunId)
            .Select(g => new IadeUrunu(g.Key, $"{g.First().Urun?.UrunKodu} - {g.First().Urun?.Ad}", g.First().Urun?.Birim ?? "Adet",
                                       g.Sum(k => k.Miktar) - iadeler.Where(i => i.UrunId == g.Key).Sum(i => i.Miktar)))
            .Where(u => u.Kalan > 0)
            .OrderBy(u => u.Ad)
            .ToList();
        return IslemSonucu<List<IadeUrunu>>.Basari(liste);
    }

    // Kâr raporu iadeyi KDV'siz tutar ve malın maliyetiyle düşer; ikisi iade anında belirlenip kayda yazılır.
    // Ürünlü iade: Ürünün KDV oranı ve bu bayiye satılırken yazılan ortalama maliyet (yoksa bugünkü alış fiyatı).
    // Fiyat farkı: Bayinin aldığı malların ortalama KDV oranı; mal geri gelmediği için maliyet yoktur.
    private async Task<(decimal KdvOrani, decimal? Maliyet)> IadeKarBilgisiAsync(int bayiId, Urun? urun)
    {
        const decimal varsayilanKdv = 20;
        var kalemler = _siparisler is null ? [] :
            (await _siparisler.KalemleriyleListeleAsync(new DateTime(2000, 1, 1), Simdi.AddDays(1)))
            .Where(s => s.BayiId == bayiId && (s.Durum is SiparisDurumu.SevkEdildi or SiparisDurumu.TeslimEdildi))
            .SelectMany(s => s.Kalemler).ToList();

        if (urun is null)
        {
            decimal matrah = kalemler.Sum(k => k.IskontoluTutar);
            return (matrah > 0 ? kalemler.Sum(k => k.KdvTutari) * 100 / matrah : varsayilanKdv, null);
        }

        var maliyetli = kalemler.Where(k => k.UrunId == urun.Id && k.BirimMaliyet is not null).ToList();
        decimal? maliyet = maliyetli.Count > 0
            ? Math.Round(maliyetli.Sum(k => k.Miktar * k.BirimMaliyet!.Value) / maliyetli.Sum(k => k.Miktar), 4)
            : urun.AlisFiyati > 0 ? urun.AlisFiyati : null;
        return (urun.KdvOrani, maliyet);
    }

    // İade: Bayi malı geri gönderdi veya fiyat farkı verildi. Bayinin borcu azalır (alacak yazılır).
    // urunId verilirse mal depoya geri girer: Stok artar ve stok hareketi yazılır.
    // urunId verilmezse (fiyat farkı) stok değişmez.
    public async Task<IslemSonucu<CariHareket>> IadeAsync(int bayiId, decimal tutar, string aciklama, int? urunId = null, int miktar = 0)
    {
        // İade parasal bir işlem olduğu için faturayı kesen (muhasebe) yapar.
        if (YetkiHatasi(Yetki.Fatura) is string yetkiHatasi) return IslemSonucu<CariHareket>.Hata(yetkiHatasi);
        if (string.IsNullOrWhiteSpace(aciklama)) return IslemSonucu<CariHareket>.Hata("İade açıklaması yazılmalı.");

        var bayi = await _bayiler.GetirAsync(bayiId);
        if (bayi is null) return IslemSonucu<CariHareket>.Hata("Bayi bulunamadı.");

        // Ürünlü iade kontrolleri: Hiçbir nesneyi değiştirmeden ÖNCE yapılır.
        Urun? urun = null;
        if (urunId is int id)
        {
            if (Oturum.KullaniciId is null) return IslemSonucu<CariHareket>.Hata("Önce giriş yapın.");
            if (miktar <= 0) return IslemSonucu<CariHareket>.Hata("İade miktarı sıfırdan büyük olmalı.");

            var urunler = await IadeEdilebilirUrunlerAsync(bayiId);
            if (!urunler.Basarili) return IslemSonucu<CariHareket>.Hata(urunler.Mesaj);
            var secilen = urunler.Veri!.FirstOrDefault(u => u.UrunId == id);
            if (secilen is null) return IslemSonucu<CariHareket>.Hata("Bu ürün bayiye sevk edilmemiş veya tamamı iade edilmiş.");
            if (miktar > secilen.Kalan)
                return IslemSonucu<CariHareket>.Hata($"Bu üründen en fazla {secilen.Kalan} {secilen.Birim} iade edilebilir.");

            urun = await _urunler!.GetirAsync(id);
            if (urun is null) return IslemSonucu<CariHareket>.Hata("Ürün bulunamadı.");
        }

        CariHareket hareket;
        try
        {
            // ÇOK BİÇİMLİLİK: IadeIslemi de bir ICariIslem; alacak tarafına yazar.
            var (kdvOrani, maliyet) = await IadeKarBilgisiAsync(bayiId, urun);
            ICariIslem islem = new IadeIslemi(bayiId, tutar, aciklama.Trim())
            {
                UrunId = urun?.Id,
                Miktar = urun is null ? null : miktar,
                KdvHaric = Math.Round(tutar / (1 + kdvOrani / 100m), 2),
                BirimMaliyet = maliyet
            };
            hareket = islem.HareketOlustur();   // Tutar 0 veya eksiyse CariHareket hata fırlatır.
            urun?.StokGir(miktar);              // Mal depoya geri girdi (fiyat farkında urun null, stok değişmez).
        }
        catch (IsKuraliException ex)
        {
            return IslemSonucu<CariHareket>.Hata(ex.Message);
        }

        if (urun != null)
        {
            string not = $"{IadeOneki(bayi)}: {aciklama.Trim()}";
            await _stokHareketleri!.EkleAsync(new StokHareket
            {
                UrunId = urun.Id,
                Tarih = Simdi,
                HareketTipi = StokHareketTipi.Giris,
                Miktar = miktar,
                Aciklama = not.Length > 300 ? not[..300] : not,   // Sütun en fazla 300 karakter
                KullaniciId = Oturum.KullaniciId!.Value
            });
        }

        await _cariHareketler.EkleAsync(hareket);
        // Cari hareket, ürün stoğu ve stok hareketi tek KaydetAsync ile yazılır: Ya hepsi ya hiçbiri (transaction).
        await _cariHareketler.KaydetAsync();
        await _log.YazAsync("CariHareket", hareket.Id, "Iade", yeniDeger: $"Bayi {bayiId} | {tutar:N2} TL | {(urun is null ? "" : $"{miktar} {urun.Birim} {urun.UrunKodu} | ")}{aciklama.Trim()}");
        return IslemSonucu<CariHareket>.Basari(hareket, $"{bayi.Unvan} için {tutar:N2} TL iade kaydedildi." +
            (urun is null ? "" : $" {urun.Ad} stoğu: {urun.StokMiktari}."));
    }
}
