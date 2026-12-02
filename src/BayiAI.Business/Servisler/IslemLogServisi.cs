using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// İşlem kayıtları ekranındaki bir satır: Kullanıcı Id yerine adı yazar.
public record IslemLogSatiri(int Id, DateTime Tarih, string Kullanici, string Tablo, int KayitId, string Islem,
                             string? EskiDeger, string? YeniDeger);

// "Kim, ne zaman, hangi kayıtta ne yaptı?" bilgisini IslemLog tablosuna yazar.
// : ServisBase → ServisBase'den miras alır (Oturum, Simdi gibi şeyleri hazır kullanır).
public class IslemLogServisi : ServisBase
{
    // _ ile başlayan isim: Sınıfa özel (private) alan olduğunu gösteren yaygın bir alışkanlık.
    private readonly IRepository<IslemLog> _loglar;
    // İsteğe bağlı: Sadece log ekranında kullanıcı adını yazmak için. Verilmezse "#Id" yazar.
    private readonly IRepository<Kullanici>? _kullanicilar;

    // Bu servis oluşturulurken log tablosunun deposu, oturum ve (isteğe bağlı) saat verilir.
    // TimeProvider? saat = null: Bu parametre verilmeyebilir, verilmezse null.
    // : base(oturum, saat) → ServisBase'in constructor'ını çağırır.
    public IslemLogServisi(IRepository<IslemLog> loglar, OturumBilgisi oturum, TimeProvider? saat = null,
                           IRepository<Kullanici>? kullanicilar = null)
        : base(oturum, saat)
    {
        _loglar = loglar;
        _kullanicilar = kullanicilar;
    }

    // Bir log satırı ekler ve hemen kaydeder.
    // tabloAdi: "Bayi", kayitId: 5, islem: "Guncelle" gibi. Eski/yeni değer isteğe bağlı.
    public async Task YazAsync(string tabloAdi, int kayitId, string islem, string? eskiDeger = null, string? yeniDeger = null)
    {
        // new IslemLog { ... }: Nesne oluşturup özelliklerini aynı anda doldurma (object initializer).
        await _loglar.EkleAsync(new IslemLog
        {
            KullaniciId = Oturum.KullaniciId,   // İşlemi yapan kişi
            Tarih = Simdi,                      // Ne zaman
            TabloAdi = tabloAdi,                // Hangi tablo
            KayitId = kayitId,                  // Hangi kayıt
            Islem = islem,                      // Ne yapıldı
            EskiDeger = eskiDeger,              // Önceki hali
            YeniDeger = yeniDeger               // Sonraki hali
        });
        await _loglar.KaydetAsync();
    }

    // İki tarih arasındaki logları getirir. Tablo adı verilirse sadece o tablonun loglarını.
    // (tabloAdi == null || ...) → tablo adı verilmediyse bu şartı atla demek.
    public Task<List<IslemLog>> ListeleAsync(DateTime baslangic, DateTime bitis, string? tabloAdi = null) =>
        _loglar.ListeleAsync(x => x.Tarih >= baslangic && x.Tarih < bitis
                                  && (tabloAdi == null || x.TabloAdi == tabloAdi));

    // İşlem kayıtları ekranı: İki tarih arası (iki gün de dahil), en yeni en üstte.
    // Yetki kontrolü burada: Loglar şifre içermez ama kim neyi değiştirdi bilgisi sadece yetkiliye açık.
    public async Task<IslemSonucu<List<IslemLogSatiri>>> LogSatirlariAsync(DateTime baslangic, DateTime bitis,
                                                                           string? tabloAdi = null, int? kullaniciId = null)
    {
        if (YetkiHatasi(Yetki.LogGoruntule) is string hata) return IslemSonucu<List<IslemLogSatiri>>.Hata(hata);
        if (bitis.Date < baslangic.Date) return IslemSonucu<List<IslemLogSatiri>>.Hata("Bitiş tarihi başlangıçtan önce olamaz.");

        DateTime bas = baslangic.Date, son = bitis.Date.AddDays(1);
        var loglar = await _loglar.ListeleAsync(x => x.Tarih >= bas && x.Tarih < son
                                                     && (tabloAdi == null || x.TabloAdi == tabloAdi)
                                                     && (kullaniciId == null || x.KullaniciId == kullaniciId));

        var adlar = _kullanicilar is null
            ? new Dictionary<int, string>()
            : (await _kullanicilar.ListeleAsync()).ToDictionary(k => k.Id, k => $"{k.AdSoyad} ({k.KullaniciAdi})");

        var satirlar = loglar
            .OrderByDescending(x => x.Tarih).ThenByDescending(x => x.Id)
            .Select(x => new IslemLogSatiri(x.Id, x.Tarih,
                x.KullaniciId is int id ? adlar.GetValueOrDefault(id, $"#{id}") : "Sistem",
                x.TabloAdi, x.KayitId, x.Islem, x.EskiDeger, x.YeniDeger))
            .ToList();
        return IslemSonucu<List<IslemLogSatiri>>.Basari(satirlar);
    }
}
