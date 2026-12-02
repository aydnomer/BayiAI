using BayiAI.Business.Dogrulama;
using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// Sabit tanımlar: Bölge, kategori, kasa/banka hesabı.
// Listeleme: Bu tanımları kullanan ekranların yetkisi yeter (örn. bayi formu bölge listesini görmeli).
// Ekleme / düzenleme / silme: Sadece "Ayarlar" yetkisi (Admin).
// Silme kuralı: Kullanılan tanım silinemez (bayisi olan bölge, ürünü olan kategori, tahsilatı olan kasa).
public class TanimServisi : ServisBase
{
    private readonly IRepository<Bolge> _bolgeler;
    private readonly IRepository<Kategori> _kategoriler;
    private readonly IRepository<KasaBanka> _kasaBankalar;
    private readonly IRepository<Bayi> _bayiler;
    private readonly IRepository<Urun> _urunler;
    private readonly IRepository<Tahsilat> _tahsilatlar;
    private readonly IslemLogServisi _log;
    private readonly IRepository<Masraf>? _masraflar;   // Masraf yapılmış hesap silinemesin diye (isteğe bağlı)

    public TanimServisi(IRepository<Bolge> bolgeler, IRepository<Kategori> kategoriler, IRepository<KasaBanka> kasaBankalar,
                        IRepository<Bayi> bayiler, IRepository<Urun> urunler, IRepository<Tahsilat> tahsilatlar,
                        IslemLogServisi log, OturumBilgisi oturum, TimeProvider? saat = null,
                        IRepository<Masraf>? masraflar = null)
        : base(oturum, saat)
    {
        _bolgeler = bolgeler;
        _kategoriler = kategoriler;
        _kasaBankalar = kasaBankalar;
        _bayiler = bayiler;
        _urunler = urunler;
        _tahsilatlar = tahsilatlar;
        _log = log;
        _masraflar = masraflar;
    }

    // ==================== BÖLGE ====================

    public async Task<IslemSonucu<List<Bolge>>> BolgeListeleAsync()
    {
        if (YetkiHatasi(Yetki.BayiGoruntule) is string hata) return IslemSonucu<List<Bolge>>.Hata(hata);
        var liste = await _bolgeler.ListeleAsync();
        return IslemSonucu<List<Bolge>>.Basari(liste.OrderBy(x => x.Ad).ToList());
    }

    // Id = 0 ise ekler, değilse günceller.
    public async Task<IslemSonucu<Bolge>> BolgeKaydetAsync(Bolge bolge)
    {
        if (YetkiHatasi(Yetki.Ayarlar) is string yetkiHatasi) return IslemSonucu<Bolge>.Hata(yetkiHatasi);

        bolge.Ad = bolge.Ad.Trim();
        if (bolge.Ad.Length == 0) return IslemSonucu<Bolge>.Hata("Bölge adı boş olamaz.");
        if (bolge.Ad.Length > 50) return IslemSonucu<Bolge>.Hata("Bölge adı en fazla 50 karakter olabilir.");

        // Aynı adda başka bölge var mı? (Veritabanında da UNIQUE index var, burada kullanıcıya düzgün mesaj veriyoruz.)
        int id = bolge.Id;
        if (await _bolgeler.VarMiAsync(x => x.Ad == bolge.Ad && x.Id != id))
            return IslemSonucu<Bolge>.Hata($"'{bolge.Ad}' adında bir bölge zaten var.");

        // Ortak kaydetme kodunu aşağıdaki generic yardımcı metot yapıyor.
        return await KaydetVeLoglaAsync(_bolgeler, bolge, "Bolge", bolge.Ad);
    }

    public async Task<IslemSonucu<bool>> BolgeSilAsync(int bolgeId)
    {
        if (YetkiHatasi(Yetki.Ayarlar) is string yetkiHatasi) return IslemSonucu<bool>.Hata(yetkiHatasi);

        var bolge = await _bolgeler.GetirAsync(bolgeId);
        if (bolge is null) return IslemSonucu<bool>.Hata("Bölge bulunamadı.");

        if (await _bayiler.VarMiAsync(x => x.BolgeId == bolgeId))
            return IslemSonucu<bool>.Hata($"'{bolge.Ad}' bölgesinde bayi var, silinemez. Önce bayileri başka bölgeye taşıyın.");

        return await SilVeLoglaAsync(_bolgeler, bolge, "Bolge", bolge.Ad);
    }

    // ==================== KATEGORİ ====================

    public async Task<IslemSonucu<List<Kategori>>> KategoriListeleAsync()
    {
        if (YetkiHatasi(Yetki.UrunGoruntule) is string hata) return IslemSonucu<List<Kategori>>.Hata(hata);
        var liste = await _kategoriler.ListeleAsync();
        return IslemSonucu<List<Kategori>>.Basari(liste.OrderBy(x => x.Ad).ToList());
    }

    public async Task<IslemSonucu<Kategori>> KategoriKaydetAsync(Kategori kategori)
    {
        if (YetkiHatasi(Yetki.Ayarlar) is string yetkiHatasi) return IslemSonucu<Kategori>.Hata(yetkiHatasi);

        kategori.Ad = kategori.Ad.Trim();
        if (kategori.Ad.Length == 0) return IslemSonucu<Kategori>.Hata("Kategori adı boş olamaz.");
        if (kategori.Ad.Length > 100) return IslemSonucu<Kategori>.Hata("Kategori adı en fazla 100 karakter olabilir.");

        int id = kategori.Id;
        int? ustId = kategori.UstKategoriId;

        // Aynı üst kategorinin altında aynı isim iki kez olmasın. ("İçecek > Su" ve "Gıda > Su" olabilir.)
        if (await _kategoriler.VarMiAsync(x => x.Ad == kategori.Ad && x.UstKategoriId == ustId && x.Id != id))
            return IslemSonucu<Kategori>.Hata($"Bu seviyede '{kategori.Ad}' adında bir kategori zaten var.");

        if (ustId is int ust)
        {
            if (!await _kategoriler.VarMiAsync(x => x.Id == ust))
                return IslemSonucu<Kategori>.Hata("Üst kategori bulunamadı.");

            // DÖNGÜ KONTROLÜ: Kategori kendisinin veya kendi alt kategorisinin altına konamaz.
            // Örn. "İçecek" → üstü "Su" yapılırsa ve "Su"nun üstü zaten "İçecek" ise sonsuz döngü olur.
            if (id != 0 && await DonguVarMiAsync(id, ust))
                return IslemSonucu<Kategori>.Hata("Kategori kendi alt kategorisinin altına taşınamaz.");
        }

        return await KaydetVeLoglaAsync(_kategoriler, kategori, "Kategori", kategori.Ad);
    }

    public async Task<IslemSonucu<bool>> KategoriSilAsync(int kategoriId)
    {
        if (YetkiHatasi(Yetki.Ayarlar) is string yetkiHatasi) return IslemSonucu<bool>.Hata(yetkiHatasi);

        var kategori = await _kategoriler.GetirAsync(kategoriId);
        if (kategori is null) return IslemSonucu<bool>.Hata("Kategori bulunamadı.");

        if (await _urunler.VarMiAsync(x => x.KategoriId == kategoriId))
            return IslemSonucu<bool>.Hata($"'{kategori.Ad}' kategorisinde ürün var, silinemez.");
        if (await _kategoriler.VarMiAsync(x => x.UstKategoriId == kategoriId))
            return IslemSonucu<bool>.Hata($"'{kategori.Ad}' kategorisinin alt kategorileri var, önce onları silin.");

        return await SilVeLoglaAsync(_kategoriler, kategori, "Kategori", kategori.Ad);
    }

    // Yeni üstten başlayıp yukarı doğru tırmanır. Yolda kategorinin kendisine rastlarsak döngü var demektir.
    private async Task<bool> DonguVarMiAsync(int kategoriId, int yeniUstId)
    {
        int? simdiki = yeniUstId;
        // Güvenlik için en fazla 50 seviye tırman (bozuk veride sonsuz döngüye girmeyelim).
        for (int adim = 0; adim < 50 && simdiki is int kontrolId; adim++)
        {
            if (kontrolId == kategoriId) return true;
            var k = await _kategoriler.GetirAsync(kontrolId);
            simdiki = k?.UstKategoriId;
        }
        return false;
    }

    // ==================== KASA / BANKA ====================

    public async Task<IslemSonucu<List<KasaBanka>>> KasaBankaListeleAsync()
    {
        if (YetkiHatasi(Yetki.Tahsilat) is string hata) return IslemSonucu<List<KasaBanka>>.Hata(hata);
        var liste = await _kasaBankalar.ListeleAsync();
        // Önce kasalar, sonra bankalar; her grup kendi içinde ada göre.
        return IslemSonucu<List<KasaBanka>>.Basari(liste.OrderBy(x => x.Tip).ThenBy(x => x.Ad).ToList());
    }

    public async Task<IslemSonucu<KasaBanka>> KasaBankaKaydetAsync(KasaBanka kb)
    {
        if (YetkiHatasi(Yetki.Ayarlar) is string yetkiHatasi) return IslemSonucu<KasaBanka>.Hata(yetkiHatasi);

        kb.Ad = kb.Ad.Trim();
        // IBAN'ı tek biçimde sakla: boşluksuz ve büyük harf. Boşsa null.
        kb.Iban = string.IsNullOrWhiteSpace(kb.Iban) ? null : kb.Iban.Replace(" ", "").ToUpperInvariant();

        var hatalar = new List<string>();
        if (kb.Ad.Length == 0) hatalar.Add("Ad boş olamaz.");
        if (kb.Ad.Length > 100) hatalar.Add("Ad en fazla 100 karakter olabilir.");
        // Enum.IsDefined: Gelen değer enum'da tanımlı mı? (1 = Kasa, 2 = Banka; 0 veya 7 gibi değerler geçersiz)
        if (!Enum.IsDefined(kb.Tip)) hatalar.Add("Tür seçilmeli (kasa veya banka).");
        if (kb.Tip == KasaBankaTipi.Banka && !Dogrulayici.IbanGecerliMi(kb.Iban)) hatalar.Add("Banka hesabı için geçerli bir IBAN girilmeli.");
        if (kb.Tip == KasaBankaTipi.Kasa) kb.Iban = null;   // Kasanın IBAN'ı olmaz.

        int id = kb.Id;
        if (await _kasaBankalar.VarMiAsync(x => x.Ad == kb.Ad && x.Id != id))
            hatalar.Add($"'{kb.Ad}' adında bir hesap zaten var.");

        if (hatalar.Count > 0) return IslemSonucu<KasaBanka>.Hata(string.Join(Environment.NewLine, hatalar));

        return await KaydetVeLoglaAsync(_kasaBankalar, kb, "KasaBanka", $"{kb.Ad} | {kb.Tip} | {kb.Iban}");
    }

    public async Task<IslemSonucu<bool>> KasaBankaSilAsync(int kasaBankaId)
    {
        if (YetkiHatasi(Yetki.Ayarlar) is string yetkiHatasi) return IslemSonucu<bool>.Hata(yetkiHatasi);

        var kb = await _kasaBankalar.GetirAsync(kasaBankaId);
        if (kb is null) return IslemSonucu<bool>.Hata("Hesap bulunamadı.");

        if (await _tahsilatlar.VarMiAsync(x => x.KasaBankaId == kasaBankaId))
            return IslemSonucu<bool>.Hata($"'{kb.Ad}' hesabına tahsilat yapılmış, silinemez.");
        if (_masraflar is not null && await _masraflar.VarMiAsync(x => x.KasaBankaId == kasaBankaId))
            return IslemSonucu<bool>.Hata($"'{kb.Ad}' hesabından masraf ödenmiş, silinemez.");

        return await SilVeLoglaAsync(_kasaBankalar, kb, "KasaBanka", kb.Ad);
    }

    // ==================== ORTAK YARDIMCILAR ====================
    // Üç tanımın kaydetme ve silme adımları aynı. Kodu üç kez yazmak yerine generic (<T>) tek metot.
    // where T : BaseEntity → T, Id'si olan herhangi bir entity olabilir.

    private async Task<IslemSonucu<T>> KaydetVeLoglaAsync<T>(IRepository<T> depo, T kayit, string tablo, string ozet) where T : BaseEntity
    {
        bool yeni = kayit.Id == 0;
        if (yeni) await depo.EkleAsync(kayit);
        else depo.Guncelle(kayit);

        await depo.KaydetAsync();
        await _log.YazAsync(tablo, kayit.Id, yeni ? "Ekle" : "Guncelle", yeniDeger: ozet);
        return IslemSonucu<T>.Basari(kayit, yeni ? "Kayıt eklendi." : "Kayıt güncellendi.");
    }

    private async Task<IslemSonucu<bool>> SilVeLoglaAsync<T>(IRepository<T> depo, T kayit, string tablo, string ozet) where T : BaseEntity
    {
        depo.Sil(kayit);   // Soft delete: SilindiMi = true
        await depo.KaydetAsync();
        await _log.YazAsync(tablo, kayit.Id, "Sil", eskiDeger: ozet);
        return IslemSonucu<bool>.Basari(true, "Kayıt silindi.");
    }
}
