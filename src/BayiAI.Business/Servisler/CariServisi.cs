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

// Bayi borç-alacak (cari) işlemleri: bakiye, ekstre, iade.
// Bakiye işareti: Artı (+) = bayi bize borçlu. Eksi (-) = bayi fazla ödemiş (avans).
public class CariServisi : ServisBase
{
    private readonly IRepository<CariHareket> _cariHareketler;
    private readonly IRepository<Bayi> _bayiler;
    private readonly IslemLogServisi _log;

    public CariServisi(IRepository<CariHareket> cariHareketler, IRepository<Bayi> bayiler, IslemLogServisi log,
                       OturumBilgisi oturum, TimeProvider? saat = null)
        : base(oturum, saat)
    {
        _cariHareketler = cariHareketler;
        _bayiler = bayiler;
        _log = log;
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

    // İade: Bayi malı geri gönderdi veya fiyat farkı verildi. Bayinin borcu azalır (alacak yazılır).
    public async Task<IslemSonucu<CariHareket>> IadeAsync(int bayiId, decimal tutar, string aciklama)
    {
        // İade parasal bir işlem olduğu için faturayı kesen (muhasebe) yapar.
        if (YetkiHatasi(Yetki.Fatura) is string yetkiHatasi) return IslemSonucu<CariHareket>.Hata(yetkiHatasi);
        if (string.IsNullOrWhiteSpace(aciklama)) return IslemSonucu<CariHareket>.Hata("İade açıklaması yazılmalı.");

        var bayi = await _bayiler.GetirAsync(bayiId);
        if (bayi is null) return IslemSonucu<CariHareket>.Hata("Bayi bulunamadı.");

        CariHareket hareket;
        try
        {
            // ÇOK BİÇİMLİLİK: IadeIslemi de bir ICariIslem; alacak tarafına yazar.
            ICariIslem islem = new IadeIslemi(bayiId, tutar, aciklama.Trim());
            hareket = islem.HareketOlustur();   // Tutar 0 veya eksiyse CariHareket hata fırlatır.
        }
        catch (IsKuraliException ex)
        {
            return IslemSonucu<CariHareket>.Hata(ex.Message);
        }

        await _cariHareketler.EkleAsync(hareket);
        await _cariHareketler.KaydetAsync();
        await _log.YazAsync("CariHareket", hareket.Id, "Iade", yeniDeger: $"Bayi {bayiId} | {tutar:N2} TL | {aciklama.Trim()}");
        return IslemSonucu<CariHareket>.Basari(hareket, $"{bayi.Unvan} için {tutar:N2} TL iade kaydedildi.");
    }
}
