using BayiAI.Business.Dogrulama;
using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// Firma bilgileri ve genel ayarlar. Tabloda tek satır vardır (migration ile Id = 1 olarak eklendi).
// Okuma: Giriş yapan herkes (fatura ve raporların üstünde firma adı lazım).
// Değiştirme: Sadece "Ayarlar" yetkisi (Admin).
public class AyarServisi : ServisBase
{
    private readonly IRepository<FirmaAyar> _ayarlar;
    private readonly IslemLogServisi _log;

    public AyarServisi(IRepository<FirmaAyar> ayarlar, IslemLogServisi log, OturumBilgisi oturum, TimeProvider? saat = null)
        : base(oturum, saat)
    {
        _ayarlar = ayarlar;
        _log = log;
    }

    public async Task<IslemSonucu<FirmaAyar>> GetirAsync()
    {
        if (!Oturum.GirisYapildiMi) return IslemSonucu<FirmaAyar>.Hata("Önce giriş yapın.");

        // BulAsync(x => true): Filtresiz, ilk satırı getir. Tek satır olduğu için o satır gelir.
        var ayar = await _ayarlar.BulAsync(x => true);
        return ayar is null
            ? IslemSonucu<FirmaAyar>.Hata("Firma ayarları bulunamadı. Veritabanı güncel mi? (Update-Database)")
            : IslemSonucu<FirmaAyar>.Basari(ayar);
    }

    // Ekrandan gelen değerleri mevcut satıra yazar. Yeni satır EKLEMEZ (tablo tek satırlık).
    public async Task<IslemSonucu<FirmaAyar>> KaydetAsync(FirmaAyar yeni)
    {
        if (YetkiHatasi(Yetki.Ayarlar) is string yetkiHatasi) return IslemSonucu<FirmaAyar>.Hata(yetkiHatasi);

        var ayar = await _ayarlar.BulAsync(x => true);
        if (ayar is null) return IslemSonucu<FirmaAyar>.Hata("Firma ayarları bulunamadı.");

        // Boş bırakılan alanları null yap, dolu olanların boşluklarını temizle.
        // static yerel fonksiyon: Sadece bu metodun içinde kullanılan küçük yardımcı.
        static string? Temiz(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

        string unvan = yeni.Unvan.Trim();
        string? vergiNo = Temiz(yeni.VergiNo);
        string? eposta = Temiz(yeni.Eposta);
        string? telefon = Temiz(yeni.Telefon);

        var hatalar = new List<string>();
        if (unvan.Length == 0) hatalar.Add("Firma unvanı boş olamaz.");
        if (unvan.Length > 200) hatalar.Add("Firma unvanı en fazla 200 karakter olabilir.");
        // Vergi no zorunlu değil ama girildiyse geçerli olmalı.
        if (vergiNo != null && !Dogrulayici.VergiNoGecerliMi(vergiNo)) hatalar.Add("Vergi/T.C. kimlik numarası geçersiz.");
        if (!Dogrulayici.EpostaGecerliMi(eposta)) hatalar.Add("E-posta adresi geçersiz.");
        if (!Dogrulayici.TelefonGecerliMi(telefon)) hatalar.Add("Telefon numarası 10-11 haneli olmalı.");
        // Ürün servisindeki geçerli KDV listesini kullanıyoruz: Kural tek yerde dursun.
        if (!UrunServisi.GecerliKdvOranlari.Contains(yeni.VarsayilanKdvOrani)) hatalar.Add("Varsayılan KDV 0, 1, 10 veya 20 olmalı.");
        if (yeni.VarsayilanVadeGun < 0 || yeni.VarsayilanVadeGun > 365) hatalar.Add("Vade günü 0 ile 365 arasında olmalı.");
        // Logo en fazla 1 MB olsun, veritabanı şişmesin. 1024 * 1024 bayt = 1 MB.
        if (yeni.Logo is { Length: > 1024 * 1024 }) hatalar.Add("Logo en fazla 1 MB olabilir.");

        if (hatalar.Count > 0) return IslemSonucu<FirmaAyar>.Hata(string.Join(Environment.NewLine, hatalar));

        string eski = Ozet(ayar);

        // Değerleri veritabanındaki satıra kopyala.
        ayar.Unvan = unvan;
        ayar.VergiNo = vergiNo;
        ayar.VergiDairesi = Temiz(yeni.VergiDairesi);
        ayar.Adres = Temiz(yeni.Adres);
        ayar.Telefon = telefon;
        ayar.Eposta = eposta;
        ayar.Logo = yeni.Logo;
        ayar.VarsayilanKdvOrani = yeni.VarsayilanKdvOrani;
        ayar.VarsayilanVadeGun = yeni.VarsayilanVadeGun;
        ayar.KritikStokUyarisi = yeni.KritikStokUyarisi;

        _ayarlar.Guncelle(ayar);
        await _ayarlar.KaydetAsync();
        await _log.YazAsync("FirmaAyar", ayar.Id, "Guncelle", eski, Ozet(ayar));
        return IslemSonucu<FirmaAyar>.Basari(ayar, "Firma ayarları kaydedildi.");
    }

    private static string Ozet(FirmaAyar a) =>
        $"{a.Unvan} | VKN {a.VergiNo} | KDV %{a.VarsayilanKdvOrani} | Vade {a.VarsayilanVadeGun} gün | Logo {(a.Logo is null ? "yok" : "var")}";
}
