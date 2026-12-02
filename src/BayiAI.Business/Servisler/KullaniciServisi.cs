using BayiAI.Business.Dogrulama;
using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// Kullanıcı yönetimi (sadece Admin) ve kullanıcının kendi şifresini değiştirmesi (herkes).
// Güvenlik kuralları:
//  1) Yeni kullanıcıya ve sıfırlanan şifreye "geçici şifre" verilir; ilk girişte değiştirmek zorundadır.
//  2) Kimse kendini pasif yapamaz ve kendi Admin rolünü kaldıramaz (kendini sistemden kilitlemesin).
//  3) Sistemde en az bir aktif Admin her zaman kalır.
//  4) Şifreler asla düz metin saklanmaz; SifreHasher ile hash'lenir.
public class KullaniciServisi : ServisBase
{
    private readonly IRepository<Kullanici> _kullanicilar;
    private readonly IslemLogServisi _log;

    public KullaniciServisi(IRepository<Kullanici> kullanicilar, IslemLogServisi log,
                            OturumBilgisi oturum, TimeProvider? saat = null)
        : base(oturum, saat)
    {
        _kullanicilar = kullanicilar;
        _log = log;
    }

    public async Task<IslemSonucu<List<Kullanici>>> ListeleAsync()
    {
        if (YetkiHatasi(Yetki.KullaniciYonetimi) is string hata) return IslemSonucu<List<Kullanici>>.Hata(hata);
        var liste = await _kullanicilar.ListeleAsync();
        return IslemSonucu<List<Kullanici>>.Basari(liste.OrderBy(x => x.AdSoyad).ToList());
    }

    // Yeni kullanıcı. geciciSifre: Admin'in belirlediği ilk şifre, kullanıcı ilk girişte değiştirecek.
    // eposta / telefon: İsteğe bağlı iletişim bilgileri (şifre sıfırlama bildirimi vb. için).
    public async Task<IslemSonucu<Kullanici>> EkleAsync(string adSoyad, string kullaniciAdi, KullaniciRolu rol, string geciciSifre,
                                                        string? eposta = null, string? telefon = null)
    {
        if (YetkiHatasi(Yetki.KullaniciYonetimi) is string yetkiHatasi) return IslemSonucu<Kullanici>.Hata(yetkiHatasi);

        adSoyad = adSoyad.Trim();
        // Kullanıcı adını tek biçimde sakla: boşluksuz, küçük harf. "Ali " ve "ali" aynı kişi sayılsın.
        kullaniciAdi = kullaniciAdi.Trim().ToLowerInvariant();
        eposta = EpostaSadelestir(eposta);
        telefon = BosIseNull(telefon);

        var hatalar = new List<string>();
        IletisimKontrol(eposta, telefon, hatalar);
        if (adSoyad.Length == 0) hatalar.Add("Ad soyad boş olamaz.");
        if (adSoyad.Length > 100) hatalar.Add("Ad soyad en fazla 100 karakter olabilir.");
        if (kullaniciAdi.Length < 3) hatalar.Add("Kullanıcı adı en az 3 karakter olmalı.");
        if (kullaniciAdi.Length > 50) hatalar.Add("Kullanıcı adı en fazla 50 karakter olabilir.");
        // Kullanıcı adında boşluk olmasın: "ali veli" yerine "ali.veli".
        if (kullaniciAdi.Any(char.IsWhiteSpace)) hatalar.Add("Kullanıcı adında boşluk olamaz.");
        if (!Enum.IsDefined(rol)) hatalar.Add("Rol seçilmeli.");
        // SifreHasher.KuralHatasi: En az 8 karakter, en az bir harf ve bir rakam. Uymuyorsa mesaj döner.
        if (SifreHasher.KuralHatasi(geciciSifre) is string sifreHatasi) hatalar.Add(sifreHatasi);
        if (await _kullanicilar.VarMiAsync(x => x.KullaniciAdi == kullaniciAdi))
            hatalar.Add($"'{kullaniciAdi}' kullanıcı adı alınmış.");

        if (hatalar.Count > 0) return IslemSonucu<Kullanici>.Hata(string.Join(Environment.NewLine, hatalar));

        var kullanici = new Kullanici { AdSoyad = adSoyad, KullaniciAdi = kullaniciAdi, Rol = rol, Eposta = eposta, Telefon = telefon };
        // sonrakiGiristeDegistirsin: true → İlk girişte "şifrenizi değiştirin" uyarısı çıkar.
        kullanici.SifreAta(SifreHasher.Hashle(geciciSifre), sonrakiGiristeDegistirsin: true);

        await _kullanicilar.EkleAsync(kullanici);
        await _kullanicilar.KaydetAsync();
        // Log'a şifre YAZILMAZ. Sadece kim, hangi rolle eklendi.
        await _log.YazAsync("Kullanici", kullanici.Id, "Ekle", yeniDeger: $"{kullaniciAdi} | {adSoyad} | {rol}");
        return IslemSonucu<Kullanici>.Basari(kullanici, $"{adSoyad} eklendi. İlk girişte şifresini değiştirmesi istenecek.");
    }

    // Ad, rol ve aktiflik güncellemesi.
    // eposta / telefon null gelirse (eski çağrılar) mevcut değer korunur; boş metin gelirse silinir.
    public async Task<IslemSonucu<Kullanici>> GuncelleAsync(int kullaniciId, string adSoyad, KullaniciRolu rol, bool aktifMi,
                                                            string? eposta = null, string? telefon = null)
    {
        if (YetkiHatasi(Yetki.KullaniciYonetimi) is string yetkiHatasi) return IslemSonucu<Kullanici>.Hata(yetkiHatasi);

        var k = await _kullanicilar.GetirAsync(kullaniciId);
        if (k is null) return IslemSonucu<Kullanici>.Hata("Kullanıcı bulunamadı.");

        adSoyad = adSoyad.Trim();
        if (adSoyad.Length == 0) return IslemSonucu<Kullanici>.Hata("Ad soyad boş olamaz.");
        if (!Enum.IsDefined(rol)) return IslemSonucu<Kullanici>.Hata("Rol seçilmeli.");

        string? yeniEposta = eposta is null ? k.Eposta : EpostaSadelestir(eposta);
        string? yeniTelefon = telefon is null ? k.Telefon : BosIseNull(telefon);
        var iletisimHatalari = new List<string>();
        IletisimKontrol(yeniEposta, yeniTelefon, iletisimHatalari);
        if (iletisimHatalari.Count > 0) return IslemSonucu<Kullanici>.Hata(string.Join(Environment.NewLine, iletisimHatalari));

        // Kendini kilitleme koruması.
        bool kendisi = Oturum.KullaniciId == kullaniciId;
        if (kendisi && !aktifMi) return IslemSonucu<Kullanici>.Hata("Kendi hesabınızı pasif yapamazsınız.");
        if (kendisi && k.Rol == KullaniciRolu.Admin && rol != KullaniciRolu.Admin)
            return IslemSonucu<Kullanici>.Hata("Kendi Admin yetkinizi kaldıramazsınız.");

        // Son aktif Admin korunur: Bu kişi şu an aktif Admin'se ve Admin'likten çıkıyorsa, başka aktif Admin olmalı.
        bool adminlikBitiyor = k.Rol == KullaniciRolu.Admin && k.AktifMi && (rol != KullaniciRolu.Admin || !aktifMi);
        if (adminlikBitiyor && !await _kullanicilar.VarMiAsync(x => x.Rol == KullaniciRolu.Admin && x.AktifMi && x.Id != kullaniciId))
            return IslemSonucu<Kullanici>.Hata("Sistemde en az bir aktif Admin kalmalı.");

        string eski = Ozet(k);
        k.AdSoyad = adSoyad;
        k.Rol = rol;
        k.AktifMi = aktifMi;
        k.Eposta = yeniEposta;
        k.Telefon = yeniTelefon;

        _kullanicilar.Guncelle(k);
        await _kullanicilar.KaydetAsync();
        await _log.YazAsync("Kullanici", k.Id, "Guncelle", eski, Ozet(k));
        return IslemSonucu<Kullanici>.Basari(k, "Kullanıcı güncellendi.");
    }

    // Admin, şifresini unutan kullanıcıya yeni geçici şifre verir. Hesap kilidi de açılır.
    public async Task<IslemSonucu<bool>> SifreSifirlaAsync(int kullaniciId, string yeniGeciciSifre)
    {
        if (YetkiHatasi(Yetki.KullaniciYonetimi) is string yetkiHatasi) return IslemSonucu<bool>.Hata(yetkiHatasi);
        if (SifreHasher.KuralHatasi(yeniGeciciSifre) is string sifreHatasi) return IslemSonucu<bool>.Hata(sifreHatasi);

        var k = await _kullanicilar.GetirAsync(kullaniciId);
        if (k is null) return IslemSonucu<bool>.Hata("Kullanıcı bulunamadı.");

        // SifreAta: Hash'i değiştirir, hatalı giriş sayacını ve kilidi sıfırlar (Kullanici sınıfında).
        k.SifreAta(SifreHasher.Hashle(yeniGeciciSifre), sonrakiGiristeDegistirsin: true);
        _kullanicilar.Guncelle(k);
        await _kullanicilar.KaydetAsync();
        await _log.YazAsync("Kullanici", k.Id, "SifreSifirla");
        return IslemSonucu<bool>.Basari(true, $"{k.AdSoyad} kullanıcısının şifresi sıfırlandı.");
    }

    // Giriş yapmış kullanıcı KENDİ şifresini değiştirir. Yetki gerekmez ama eski şifreyi bilmesi gerekir.
    public async Task<IslemSonucu<bool>> SifreDegistirAsync(string eskiSifre, string yeniSifre)
    {
        if (Oturum.KullaniciId is not int id) return IslemSonucu<bool>.Hata("Önce giriş yapın.");

        var k = await _kullanicilar.GetirAsync(id);
        if (k is null) return IslemSonucu<bool>.Hata("Kullanıcı bulunamadı.");

        if (!SifreHasher.Dogrula(eskiSifre, k.SifreHash)) return IslemSonucu<bool>.Hata("Mevcut şifre yanlış.");
        if (eskiSifre == yeniSifre) return IslemSonucu<bool>.Hata("Yeni şifre eskisiyle aynı olamaz.");
        if (SifreHasher.KuralHatasi(yeniSifre) is string sifreHatasi) return IslemSonucu<bool>.Hata(sifreHatasi);

        // sonrakiGiristeDegistirsin: false → Kullanıcı kendi seçti, artık uyarı çıkmasın.
        k.SifreAta(SifreHasher.Hashle(yeniSifre), sonrakiGiristeDegistirsin: false);
        _kullanicilar.Guncelle(k);
        await _kullanicilar.KaydetAsync();
        await _log.YazAsync("Kullanici", k.Id, "SifreDegistir");
        return IslemSonucu<bool>.Basari(true, "Şifreniz değiştirildi.");
    }

    // E-posta ve telefon kontrolü. İkisi de zorunlu değil; girildiyse biçimi doğru olmalı.
    private static void IletisimKontrol(string? eposta, string? telefon, List<string> hatalar)
    {
        if (eposta?.Length > 100) hatalar.Add("E-posta en fazla 100 karakter olabilir.");
        else if (!Dogrulayici.EpostaGecerliMi(eposta)) hatalar.Add("E-posta adresi geçersiz.");
        if (telefon?.Length > 20) hatalar.Add("Telefon en fazla 20 karakter olabilir.");
        else if (!Dogrulayici.TelefonGecerliMi(telefon)) hatalar.Add("Telefon numarası 10-11 haneli olmalı.");
    }

    // Boşlukları atar, boşsa null yapar.
    private static string? BosIseNull(string? metin) => string.IsNullOrWhiteSpace(metin) ? null : metin.Trim();

    // E-posta tek biçimde saklanır: boşluksuz, küçük harf.
    private static string? EpostaSadelestir(string? eposta) => BosIseNull(eposta)?.ToLowerInvariant();

    private static string Ozet(Kullanici k) =>
        $"{k.KullaniciAdi} | {k.AdSoyad} | {k.Rol} | {(k.AktifMi ? "Aktif" : "Pasif")} | {k.Eposta} | {k.Telefon}";
}
