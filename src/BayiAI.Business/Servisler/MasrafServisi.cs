using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Exceptions;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// Masraf listesindeki bir satır (ekran ve rapor için).
public record MasrafSatiri(int Id, DateTime Tarih, string Kategori, string? Aciklama, string Hesap, decimal Tutar);

// Gelir-gider raporunun bir satırı. Gelir artı, gider eksi tutarla gelir.
public record GelirGiderSatiri(string Grup, string Kalem, decimal Tutar);

// Gelir-gider özeti: Dönemdeki tahsilatlar (gelir), masraflar (gider) ve fark.
public record GelirGiderRaporu(DateTime Baslangic, DateTime Bitis, decimal Gelir, decimal Gider, decimal Net,
                               List<GelirGiderSatiri> Satirlar);

// Firmanın giderleri (kira, maaş, yakıt...).
// İş kuralları:
//  1) Tutar sıfırdan büyük olmalı (kural Masraf sınıfının kendi içinde).
//  2) Para hangi kasadan / bankadan çıktı, seçilmeli. O hesabın bakiyesi düşer.
//  3) Kasadan (nakit) bakiyesinden fazla para çıkamaz. Bankada eksi bakiyeye (kredili hesap) izin verilir.
//  4) İleri tarihli masraf girilemez.
public class MasrafServisi : ServisBase
{
    // Ekrandaki kategori listesi. Kullanıcı listede olmayan bir kategori de yazabilir.
    public static readonly string[] Kategoriler =
    {
        "Kira", "Maaş", "Yakıt", "Elektrik / Su / Doğalgaz", "İletişim", "Kargo / Nakliye",
        "Vergi / SGK", "Bakım / Onarım", "Ofis giderleri", "Diğer"
    };

    private readonly IRepository<Masraf> _masraflar;
    private readonly IRepository<KasaBanka> _kasaBankalar;
    private readonly IRepository<Tahsilat> _tahsilatlar;
    private readonly IslemLogServisi _log;

    public MasrafServisi(IRepository<Masraf> masraflar, IRepository<KasaBanka> kasaBankalar, IRepository<Tahsilat> tahsilatlar,
                         IslemLogServisi log, OturumBilgisi oturum, TimeProvider? saat = null)
        : base(oturum, saat)
    {
        _masraflar = masraflar;
        _kasaBankalar = kasaBankalar;
        _tahsilatlar = tahsilatlar;
        _log = log;
    }

    // Yeni masraf kaydı.
    public async Task<IslemSonucu<Masraf>> EkleAsync(int kasaBankaId, DateTime tarih, string kategori, decimal tutar, string? aciklama = null)
    {
        if (YetkiHatasi(Yetki.Tahsilat) is string yetkiHatasi) return IslemSonucu<Masraf>.Hata(yetkiHatasi);
        if (Oturum.KullaniciId is not int kullaniciId) return IslemSonucu<Masraf>.Hata("Önce giriş yapın.");

        kategori = (kategori ?? "").Trim();
        aciklama = string.IsNullOrWhiteSpace(aciklama) ? null : aciklama.Trim();

        var hatalar = new List<string>();
        if (kategori.Length == 0) hatalar.Add("Masraf kategorisi seçilmeli.");
        if (kategori.Length > 50) hatalar.Add("Kategori en fazla 50 karakter olabilir.");
        if (aciklama?.Length > 300) hatalar.Add("Açıklama en fazla 300 karakter olabilir.");
        if (tarih.Date > Simdi.Date) hatalar.Add("İleri tarihli masraf girilemez.");

        var hesap = await _kasaBankalar.GetirAsync(kasaBankaId);
        if (hesap is null) hatalar.Add("Kasa veya banka hesabı seçilmeli.");
        if (hatalar.Count > 0) return IslemSonucu<Masraf>.Hata(string.Join(Environment.NewLine, hatalar));

        // Kasadaki nakitten fazla para çıkamaz.
        if (hesap!.Tip == KasaBankaTipi.Kasa)
        {
            decimal bakiye = await BakiyeAsync(kasaBankaId);
            if (tutar > bakiye)
                return IslemSonucu<Masraf>.Hata($"{hesap.Ad} bakiyesi yetersiz. Kasadaki para: {bakiye:N2} TL.");
        }

        Masraf masraf;
        try
        {
            masraf = new Masraf
            {
                KasaBankaId = kasaBankaId,
                // Bugün girilen masrafın saati de olsun (son işlemler listesinde sıralama için).
                Tarih = tarih.Date == Simdi.Date ? Simdi : tarih.Date,
                Kategori = kategori,
                Aciklama = aciklama,
                KullaniciId = kullaniciId,
                Tutar = tutar   // 0 veya eksiyse Masraf sınıfı IsKuraliException fırlatır.
            };
        }
        catch (IsKuraliException ex)
        {
            return IslemSonucu<Masraf>.Hata(ex.Message);
        }

        await _masraflar.EkleAsync(masraf);
        await _masraflar.KaydetAsync();
        await _log.YazAsync("Masraf", masraf.Id, "Ekle", yeniDeger: Ozet(masraf, hesap.Ad));
        return IslemSonucu<Masraf>.Basari(masraf, $"{tutar:N2} TL {kategori} masrafı {hesap.Ad} hesabından düşüldü.");
    }

    // Masraf silme (soft delete). Para hesaba geri döner.
    public async Task<IslemSonucu<bool>> SilAsync(int masrafId)
    {
        if (YetkiHatasi(Yetki.Tahsilat) is string yetkiHatasi) return IslemSonucu<bool>.Hata(yetkiHatasi);

        var masraf = await _masraflar.GetirAsync(masrafId);
        if (masraf is null) return IslemSonucu<bool>.Hata("Masraf bulunamadı.");

        _masraflar.Sil(masraf);
        await _masraflar.KaydetAsync();
        await _log.YazAsync("Masraf", masraf.Id, "Sil", eskiDeger: Ozet(masraf, $"Hesap {masraf.KasaBankaId}"));
        return IslemSonucu<bool>.Basari(true, "Masraf silindi.");
    }

    // İki tarih arasındaki (iki gün de dahil) masraflar, en yenisi üstte.
    public async Task<IslemSonucu<List<MasrafSatiri>>> ListeleAsync(DateTime baslangic, DateTime bitis)
    {
        if (YetkiHatasi(Yetki.Tahsilat) is string hata) return IslemSonucu<List<MasrafSatiri>>.Hata(hata);
        if (bitis.Date < baslangic.Date) return IslemSonucu<List<MasrafSatiri>>.Hata("Bitiş tarihi başlangıçtan önce olamaz.");

        DateTime bas = baslangic.Date, sonrakiGun = bitis.Date.AddDays(1);
        var masraflar = await _masraflar.ListeleAsync(x => x.Tarih >= bas && x.Tarih < sonrakiGun);
        var hesapAdlari = (await _kasaBankalar.ListeleAsync()).ToDictionary(h => h.Id, h => h.Ad);

        var liste = masraflar
            .OrderByDescending(x => x.Tarih).ThenByDescending(x => x.Id)
            .Select(x => new MasrafSatiri(x.Id, x.Tarih, x.Kategori, x.Aciklama,
                                          hesapAdlari.GetValueOrDefault(x.KasaBankaId, $"Hesap {x.KasaBankaId}"), x.Tutar))
            .ToList();
        return IslemSonucu<List<MasrafSatiri>>.Basari(liste);
    }

    // Gelir-gider raporu: Dönemdeki tahsilatlar ödeme tipine göre, masraflar kategoriye göre toplanır.
    public async Task<IslemSonucu<GelirGiderRaporu>> GelirGiderAsync(DateTime baslangic, DateTime bitis)
    {
        if (YetkiHatasi(Yetki.Tahsilat) is string hata) return IslemSonucu<GelirGiderRaporu>.Hata(hata);
        if (bitis.Date < baslangic.Date) return IslemSonucu<GelirGiderRaporu>.Hata("Bitiş tarihi başlangıçtan önce olamaz.");

        DateTime bas = baslangic.Date, sonrakiGun = bitis.Date.AddDays(1);
        var tahsilatlar = await _tahsilatlar.ListeleAsync(x => x.Tarih >= bas && x.Tarih < sonrakiGun);
        var masraflar = await _masraflar.ListeleAsync(x => x.Tarih >= bas && x.Tarih < sonrakiGun);

        var satirlar = new List<GelirGiderSatiri>();
        satirlar.AddRange(tahsilatlar
            .GroupBy(t => t.OdemeTipi)
            .OrderBy(g => g.Key)
            .Select(g => new GelirGiderSatiri("Gelir", "Tahsilat: " + TahsilatServisi.OdemeTipiAdi(g.Key), g.Sum(t => t.Tutar))));
        satirlar.AddRange(masraflar
            .GroupBy(m => m.Kategori)
            .OrderByDescending(g => g.Sum(m => m.Tutar))
            .Select(g => new GelirGiderSatiri("Gider", g.Key, -g.Sum(m => m.Tutar))));   // Gider eksi yazılır

        decimal gelir = tahsilatlar.Sum(t => t.Tutar);
        decimal gider = masraflar.Sum(m => m.Tutar);
        return IslemSonucu<GelirGiderRaporu>.Basari(new GelirGiderRaporu(bas, bitis.Date, gelir, gider, gelir - gider, satirlar));
    }

    // Bir hesabın güncel bakiyesi: Tahsilatlar - masraflar.
    private async Task<decimal> BakiyeAsync(int kasaBankaId)
    {
        var giris = (await _tahsilatlar.ListeleAsync(x => x.KasaBankaId == kasaBankaId)).Sum(x => x.Tutar);
        var cikis = (await _masraflar.ListeleAsync(x => x.KasaBankaId == kasaBankaId)).Sum(x => x.Tutar);
        return giris - cikis;
    }

    private static string Ozet(Masraf m, string hesap) =>
        $"{m.Tarih:dd.MM.yyyy} | {m.Kategori} | {m.Tutar:N2} TL | {hesap} | {m.Aciklama}";
}
