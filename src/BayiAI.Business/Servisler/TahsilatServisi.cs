using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Exceptions;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// Tahsilat: Bayiden para almak (nakit, havale, çek, kredi kartı).
// İş kuralları:
//  1) Tutar sıfırdan büyük olmalı (kural Tahsilat sınıfının kendi içinde).
//  2) Para hangi kasaya / banka hesabına girdi, seçilmeli.
//  3) Tahsilat bayinin carisine ALACAK olarak yazılır, yani borcunu azaltır.
//  4) Bayi borcundan fazla öderse kabul edilir; fazlası "avans" olarak eksi bakiyede durur.
public class TahsilatServisi : ServisBase
{
    private readonly IRepository<Tahsilat> _tahsilatlar;
    private readonly IRepository<Bayi> _bayiler;
    private readonly IRepository<KasaBanka> _kasaBankalar;
    private readonly IRepository<CariHareket> _cariHareketler;
    private readonly IslemLogServisi _log;

    public TahsilatServisi(IRepository<Tahsilat> tahsilatlar, IRepository<Bayi> bayiler, IRepository<KasaBanka> kasaBankalar,
                           IRepository<CariHareket> cariHareketler, IslemLogServisi log,
                           OturumBilgisi oturum, TimeProvider? saat = null)
        : base(oturum, saat)
    {
        _tahsilatlar = tahsilatlar;
        _bayiler = bayiler;
        _kasaBankalar = kasaBankalar;
        _cariHareketler = cariHareketler;
        _log = log;
    }

    // Tahsilat girişi. Başarılıysa mesajda bayinin yeni bakiyesi de yazar.
    public async Task<IslemSonucu<Tahsilat>> AlAsync(int bayiId, int kasaBankaId, decimal tutar,
                                                     OdemeTipi odemeTipi, string? aciklama = null)
    {
        if (YetkiHatasi(Yetki.Tahsilat) is string yetkiHatasi) return IslemSonucu<Tahsilat>.Hata(yetkiHatasi);
        if (Oturum.KullaniciId is not int kullaniciId) return IslemSonucu<Tahsilat>.Hata("Önce giriş yapın.");

        var bayi = await _bayiler.GetirAsync(bayiId);
        if (bayi is null) return IslemSonucu<Tahsilat>.Hata("Bayi bulunamadı.");

        // VarMiAsync: Kaydı getirmeden sadece "var mı?" diye sorar (SQL: SELECT CASE WHEN EXISTS ...).
        if (!await _kasaBankalar.VarMiAsync(x => x.Id == kasaBankaId))
            return IslemSonucu<Tahsilat>.Hata("Kasa veya banka hesabı seçilmeli.");

        Tahsilat tahsilat;
        try
        {
            tahsilat = new Tahsilat
            {
                BayiId = bayiId,
                KasaBankaId = kasaBankaId,
                Tarih = Simdi,
                OdemeTipi = odemeTipi,
                Aciklama = aciklama?.Trim(),
                KullaniciId = kullaniciId,
                Tutar = tutar   // 0 veya eksiyse Tahsilat sınıfı IsKuraliException fırlatır.
            };
        }
        catch (IsKuraliException ex)
        {
            return IslemSonucu<Tahsilat>.Hata(ex.Message);
        }

        // ÇOK BİÇİMLİLİK: Fatura borç yazar, tahsilat alacak yazar. Hangisi olduğunu işlemin kendisi bilir.
        ICariIslem islem = new TahsilatIslemi(tahsilat);
        await _cariHareketler.EkleAsync(islem.HareketOlustur());

        await _tahsilatlar.EkleAsync(tahsilat);
        await _tahsilatlar.KaydetAsync();   // Tahsilat ve cari hareket birlikte yazılır.
        await _log.YazAsync("Tahsilat", tahsilat.Id, "Ekle", yeniDeger: $"Bayi {bayiId} | {tutar:N2} TL | {odemeTipi}");

        // Yeni bakiyeyi hesaplayıp kullanıcıya gösterelim.
        var hareketler = await _cariHareketler.ListeleAsync(x => x.BayiId == bayiId);
        decimal bakiye = hareketler.Sum(x => x.Borc - x.Alacak);

        return IslemSonucu<Tahsilat>.Basari(tahsilat, $"{bayi.Unvan} firmasından {tutar:N2} TL tahsil edildi. Güncel bakiye: {bakiye:N2} TL.");
    }

    // Tahsilat listesi. bayiId verilirse sadece o bayinin, tarih verilirse o aralıktakiler.
    public async Task<IslemSonucu<List<Tahsilat>>> ListeleAsync(int? bayiId = null, DateTime? baslangic = null, DateTime? bitis = null)
    {
        if (!Oturum.YetkiVarMi(Yetki.Tahsilat) && !Oturum.YetkiVarMi(Yetki.CariGoruntule))
            return IslemSonucu<List<Tahsilat>>.Hata("Bu işlem için yetkiniz yok.");

        var liste = await _tahsilatlar.ListeleAsync(x =>
            (bayiId == null || x.BayiId == bayiId) &&
            (baslangic == null || x.Tarih >= baslangic) &&
            (bitis == null || x.Tarih <= bitis));

        return IslemSonucu<List<Tahsilat>>.Basari(liste.OrderByDescending(x => x.Tarih).ToList());
    }
}
