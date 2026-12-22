using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Exceptions;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// Kasa / banka hesabının özeti. Bakiye = Giriş - Çıkış.
// Giriş = o hesaba yapılan tahsilatlar, çıkış = o hesaptan ödenen masraflar.
public record KasaBakiyeSatiri(int Id, string Ad, string TipAdi, string? Iban,
                               decimal Giris, decimal Cikis, decimal Bakiye, decimal BugunGiris,
                               int IslemSayisi, DateTime? SonIslem);

// Tahsilat listesindeki bir satır (ekran için).
public record TahsilatListeSatiri(int Id, DateTime Tarih, int BayiId, string Bayi, string Hesap, string OdemeTipi,
                                  string? Aciklama, decimal Tutar);

// Bir kasa / banka hesabının hareket satırı (ekranda alttaki liste). Masraf satırının tutarı eksidir.
public record KasaHareketSatiri(DateTime Tarih, string Bayi, string OdemeTipi, string? Aciklama, decimal Tutar);

// Tahsilat: Bayiden para almak (nakit, havale, çek, kredi kartı).
// İş kuralları:
//  1) Tutar sıfırdan büyük olmalı (kural Tahsilat sınıfının kendi içinde).
//  2) Para hangi kasaya / banka hesabına girdi, seçilmeli.
//  3) Tahsilat bayinin carisine ALACAK olarak yazılır, yani borcunu azaltır.
//  4) Bayi borcundan fazla öderse kabul edilir; fazlası "avans" olarak eksi bakiyede durur.
//  5) İptal edilen tahsilatın cari alacağı da kalkar; para kasadan harcandıysa iptal edilemez.
public class TahsilatServisi : ServisBase
{
    private readonly IRepository<Tahsilat> _tahsilatlar;
    private readonly IRepository<Bayi> _bayiler;
    private readonly IRepository<KasaBanka> _kasaBankalar;
    private readonly IRepository<CariHareket> _cariHareketler;
    private readonly IslemLogServisi _log;
    private readonly IRepository<Masraf>? _masraflar;   // Kasa çıkışları (isteğe bağlı; testlerde verilmeyebilir)

    public TahsilatServisi(IRepository<Tahsilat> tahsilatlar, IRepository<Bayi> bayiler, IRepository<KasaBanka> kasaBankalar,
                           IRepository<CariHareket> cariHareketler, IslemLogServisi log,
                           OturumBilgisi oturum, TimeProvider? saat = null,
                           IRepository<Masraf>? masraflar = null)
        : base(oturum, saat)
    {
        _tahsilatlar = tahsilatlar;
        _bayiler = bayiler;
        _kasaBankalar = kasaBankalar;
        _cariHareketler = cariHareketler;
        _log = log;
        _masraflar = masraflar;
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

    // Yanlış girilen tahsilatı iptal eder. Kayıt soft delete ile işaretlenir, işlem loguna yazılır.
    // Bayinin borcu ve kasa bakiyesi eski haline döner.
    public async Task<IslemSonucu<Tahsilat>> IptalEtAsync(int tahsilatId)
    {
        if (YetkiHatasi(Yetki.Tahsilat) is string yetkiHatasi) return IslemSonucu<Tahsilat>.Hata(yetkiHatasi);

        var tahsilat = await _tahsilatlar.GetirAsync(tahsilatId);
        if (tahsilat is null) return IslemSonucu<Tahsilat>.Hata("Tahsilat bulunamadı veya daha önce iptal edilmiş.");

        // Bu para masraf olarak harcandıysa iptal kasayı eksiye düşürür.
        int hesapId = tahsilat.KasaBankaId;
        decimal giris = (await _tahsilatlar.ListeleAsync(x => x.KasaBankaId == hesapId)).Sum(x => x.Tutar);
        decimal cikis = _masraflar is null ? 0 : (await _masraflar.ListeleAsync(x => x.KasaBankaId == hesapId)).Sum(x => x.Tutar);
        if (giris - cikis - tahsilat.Tutar < 0)
            return IslemSonucu<Tahsilat>.Hata($"Tahsilat iptal edilemez: Hesapta {giris - cikis:N2} TL var, iptal için {tahsilat.Tutar:N2} TL gerekiyor.");

        var hareketIdleri = (await _cariHareketler.ListeleAsync(x => x.TahsilatId == tahsilatId)).Select(x => x.Id).ToList();
        foreach (int id in hareketIdleri)
            if (await _cariHareketler.GetirAsync(id) is CariHareket hareket) _cariHareketler.Sil(hareket);

        _tahsilatlar.Sil(tahsilat);
        await _tahsilatlar.KaydetAsync();   // Tahsilat ve cari hareket birlikte kapanır.
        await _log.YazAsync("Tahsilat", tahsilat.Id, "Iptal",
                            eskiDeger: $"Bayi {tahsilat.BayiId} | {tahsilat.Tutar:N2} TL | {tahsilat.OdemeTipi}");

        decimal bakiye = (await _cariHareketler.ListeleAsync(x => x.BayiId == tahsilat.BayiId)).Sum(x => x.Borc - x.Alacak);
        return IslemSonucu<Tahsilat>.Basari(tahsilat, $"{tahsilat.Tutar:N2} TL tahsilat iptal edildi. Bayinin güncel bakiyesi: {bakiye:N2} TL.");
    }

    // Tahsilat listesi. bayiId verilirse sadece o bayinin, tarih verilirse o aralıktakiler.
    public async Task<IslemSonucu<List<Tahsilat>>> ListeleAsync(int? bayiId = null, DateTime? baslangic = null, DateTime? bitis = null)
    {
        if (!Oturum.YetkiVarMi(Yetki.Tahsilat) && !Oturum.YetkiVarMi(Yetki.CariGoruntule))
            return IslemSonucu<List<Tahsilat>>.Hata("Bu işlem için yetkiniz yok.");

        // Tarihler gün olarak verilir (saat yok): Bitiş gününün tamamı dahil olsun diye "ertesi günün başından küçük" diyoruz.
        DateTime? bas = baslangic?.Date, sonrakiGun = bitis?.Date.AddDays(1);
        var liste = await _tahsilatlar.ListeleAsync(x =>
            (bayiId == null || x.BayiId == bayiId) &&
            (bas == null || x.Tarih >= bas) &&
            (sonrakiGun == null || x.Tarih < sonrakiGun));

        return IslemSonucu<List<Tahsilat>>.Basari(liste.OrderByDescending(x => x.Tarih).ToList());
    }

    // Tahsilat listesi ekranı için: Bayi ve hesap adlarıyla, en yenisi üstte. Tarihler dahil.
    public async Task<IslemSonucu<List<TahsilatListeSatiri>>> ListeSatirlariAsync(DateTime? baslangic = null, DateTime? bitis = null,
                                                                                 int? bayiId = null)
    {
        if (!Oturum.YetkiVarMi(Yetki.Tahsilat) && !Oturum.YetkiVarMi(Yetki.CariGoruntule))
            return IslemSonucu<List<TahsilatListeSatiri>>.Hata("Bu işlem için yetkiniz yok.");

        DateTime? bas = baslangic?.Date, sonrakiGun = bitis?.Date.AddDays(1);
        var tahsilatlar = await _tahsilatlar.ListeleAsync(x =>
            (bayiId == null || x.BayiId == bayiId) &&
            (bas == null || x.Tarih >= bas) &&
            (sonrakiGun == null || x.Tarih < sonrakiGun));
        var unvanlar = (await _bayiler.ListeleAsync()).ToDictionary(b => b.Id, b => b.Unvan);
        var hesaplar = (await _kasaBankalar.ListeleAsync()).ToDictionary(h => h.Id, h => h.Ad);

        var liste = tahsilatlar
            .OrderByDescending(t => t.Tarih).ThenByDescending(t => t.Id)
            .Select(t => new TahsilatListeSatiri(t.Id, t.Tarih, t.BayiId, unvanlar.GetValueOrDefault(t.BayiId, $"Bayi {t.BayiId}"),
                                                 hesaplar.GetValueOrDefault(t.KasaBankaId, $"Hesap {t.KasaBankaId}"),
                                                 OdemeTipiAdi(t.OdemeTipi), t.Aciklama, t.Tutar))
            .ToList();
        return IslemSonucu<List<TahsilatListeSatiri>>.Basari(liste);
    }

    // Tüm kasa ve banka hesaplarının bakiyesi. Hiç hareketi olmayan hesap da 0 bakiyeyle listelenir.
    public async Task<IslemSonucu<List<KasaBakiyeSatiri>>> KasaBakiyeleriAsync()
    {
        if (YetkiHatasi(Yetki.Tahsilat) is string hata) return IslemSonucu<List<KasaBakiyeSatiri>>.Hata(hata);

        DateTime bugun = Simdi.Date;
        var hesaplar = await _kasaBankalar.ListeleAsync();
        var tahsilatlar = await _tahsilatlar.ListeleAsync();
        var masraflar = _masraflar is null ? new List<Masraf>() : await _masraflar.ListeleAsync();
        var masrafGruplari = masraflar.GroupBy(m => m.KasaBankaId).ToDictionary(g => g.Key, g => g.ToList());

        // Tahsilatları hesaba göre grupla: KasaBankaId → o hesabın tahsilatları (SQL: GROUP BY KasaBankaId).
        var gruplar = tahsilatlar.GroupBy(t => t.KasaBankaId).ToDictionary(g => g.Key, g => g.ToList());

        var liste = hesaplar
            .Select(h =>
            {
                var hesabin = gruplar.GetValueOrDefault(h.Id) ?? new List<Tahsilat>();
                decimal giris = hesabin.Sum(t => t.Tutar);
                var hesabinMasraflari = masrafGruplari.GetValueOrDefault(h.Id) ?? new List<Masraf>();
                decimal cikis = hesabinMasraflari.Sum(m => m.Tutar);
                // Son işlem: Tahsilat ve masrafların en yenisi.
                var tarihler = hesabin.Select(t => t.Tarih).Concat(hesabinMasraflari.Select(m => m.Tarih)).ToList();
                return new KasaBakiyeSatiri(
                    h.Id, h.Ad, h.Tip == KasaBankaTipi.Kasa ? "Kasa" : "Banka", h.Iban,
                    giris, cikis, giris - cikis,
                    hesabin.Where(t => t.Tarih >= bugun).Sum(t => t.Tutar),
                    hesabin.Count + hesabinMasraflari.Count,
                    tarihler.Count > 0 ? tarihler.Max() : null);
            })
            .OrderBy(x => x.TipAdi).ThenBy(x => x.Ad)
            .ToList();

        return IslemSonucu<List<KasaBakiyeSatiri>>.Basari(liste);
    }

    // Bir hesabın hareketleri, en yenisi üstte.
    public async Task<IslemSonucu<List<KasaHareketSatiri>>> KasaHareketleriAsync(int kasaBankaId)
    {
        if (YetkiHatasi(Yetki.Tahsilat) is string hata) return IslemSonucu<List<KasaHareketSatiri>>.Hata(hata);

        var tahsilatlar = await _tahsilatlar.ListeleAsync(x => x.KasaBankaId == kasaBankaId);
        var unvanlar = (await _bayiler.ListeleAsync()).ToDictionary(b => b.Id, b => b.Unvan);   // BayiId → Unvan

        var girisler = tahsilatlar
            .Select(t => (t.Tarih, t.Id, Satir: new KasaHareketSatiri(t.Tarih, unvanlar.GetValueOrDefault(t.BayiId, $"Bayi {t.BayiId}"),
                                                                     OdemeTipiAdi(t.OdemeTipi), t.Aciklama, t.Tutar)));

        // Masraflar çıkış olduğu için eksi tutarla listelenir.
        var masraflar = _masraflar is null ? new List<Masraf>() : await _masraflar.ListeleAsync(x => x.KasaBankaId == kasaBankaId);
        var cikislar = masraflar
            .Select(m => (m.Tarih, m.Id, Satir: new KasaHareketSatiri(m.Tarih, "—", "Masraf: " + m.Kategori, m.Aciklama, -m.Tutar)));

        var liste = girisler.Concat(cikislar)
            .OrderByDescending(x => x.Tarih).ThenByDescending(x => x.Id)
            .Select(x => x.Satir)
            .ToList();

        return IslemSonucu<List<KasaHareketSatiri>>.Basari(liste);
    }

    // Ekranda görünecek Türkçe ödeme tipi adı.
    public static string OdemeTipiAdi(OdemeTipi tip) => tip switch
    {
        OdemeTipi.Nakit => "Nakit",
        OdemeTipi.Havale => "Havale / EFT",
        OdemeTipi.Cek => "Çek",
        OdemeTipi.KrediKarti => "Kredi kartı",
        _ => tip.ToString()
    };
}
