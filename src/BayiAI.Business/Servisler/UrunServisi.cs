using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Exceptions;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// Ürün kartı ve stok girişi işlemleri.
public class UrunServisi : ServisBase
{
    // Türkiye'de geçerli KDV oranları. Bunların dışında bir oran girilemez.
    public static readonly decimal[] GecerliKdvOranlari = { 0, 1, 10, 20 };

    private readonly IRepository<Urun> _urunler;
    private readonly IRepository<StokHareket> _stokHareketleri;
    private readonly IslemLogServisi _log;
    private readonly ISiparisRepository? _siparisler;          // Sadece silme kontrolü için
    private readonly IRepository<BayiOzelFiyat>? _ozelFiyatlar;   // Sadece silme kontrolü için

    public UrunServisi(IRepository<Urun> urunler, IRepository<StokHareket> stokHareketleri,
                       IslemLogServisi log, OturumBilgisi oturum, TimeProvider? saat = null,
                       ISiparisRepository? siparisler = null, IRepository<BayiOzelFiyat>? ozelFiyatlar = null)
        : base(oturum, saat)
    {
        _urunler = urunler;
        _stokHareketleri = stokHareketleri;
        _log = log;
        _siparisler = siparisler;
        _ozelFiyatlar = ozelFiyatlar;
    }

    // Ürün listesi: ad veya kodda arama, kategoriye göre filtre.
    public async Task<IslemSonucu<List<Urun>>> ListeleAsync(string? arama = null, int? kategoriId = null)
    {
        if (YetkiHatasi(Yetki.UrunGoruntule) is string hata) return IslemSonucu<List<Urun>>.Hata(hata);

        var aranan = string.IsNullOrWhiteSpace(arama) ? null : arama.Trim();
        var liste = await _urunler.ListeleAsync(x =>
            (aranan == null || x.Ad.Contains(aranan) || x.UrunKodu.Contains(aranan)) &&
            (kategoriId == null || x.KategoriId == kategoriId));

        return IslemSonucu<List<Urun>>.Basari(liste.OrderBy(x => x.Ad).ToList());
    }

    // Stoğu kritik seviyede veya altında olan aktif ürünler. Ana ekranda kırmızı uyarı olarak göstereceğiz.
    public Task<List<Urun>> KritikStokListesiAsync() =>
        _urunler.ListeleAsync(x => x.AktifMi && x.StokMiktari <= x.KritikStok);

    // Ürün ekle (Id = 0) veya güncelle.
    // alisFiyati: Ürünün maliyeti (KDV hariç). Yeni üründe ZORUNLU: Maliyeti bilinmeyen ürünün kârı hesaplanamaz.
    // Güncellemede null ise dokunulmaz (stok girişleri ortalamayı arada değiştirmiş olabilir); ama kayıtlı maliyet de yoksa istenir.
    // Pasif ürün satılamadığı için ondan istenmez.
    // Kayıtlı maliyeti sadece KarGoruntule yetkisi olanlar görür. Depo yeni ürünün maliyetini yazar ama sonra göremez.
    // Muhasebe mevcut ürünün alış fiyatını AlisFiyatiKaydetAsync ile girer.
    // Depo mevcut ürünün diğer bilgilerini düzenler; görmediği maliyetin üzerine yazamaz, ondan maliyet istenmez.
    public async Task<IslemSonucu<Urun>> KaydetAsync(Urun urun, decimal? alisFiyati = null)
    {
        if (YetkiHatasi(Yetki.UrunDuzenle) is string yetkiHatasi) return IslemSonucu<Urun>.Hata(yetkiHatasi);

        bool maliyetYetkisi = Oturum.YetkiVarMi(Yetki.KarGoruntule);
        if (!maliyetYetkisi && urun.Id != 0 && alisFiyati is not null) return IslemSonucu<Urun>.Hata(MaliyetYetkiMesaji);

        // Ürün kodunu büyük harfe çevir: "su-05" → "SU-05". InvariantCulture: Türkçe i/İ sorununu önler.
        urun.UrunKodu = urun.UrunKodu.Trim().ToUpperInvariant();
        urun.Ad = urun.Ad.Trim();

        var hatalar = new List<string>();
        if (urun.UrunKodu.Length == 0) hatalar.Add("Ürün kodu boş olamaz.");
        if (urun.Ad.Length == 0) hatalar.Add("Ürün adı boş olamaz.");
        if (urun.ListeFiyati <= 0) hatalar.Add("Liste fiyatı sıfırdan büyük olmalı.");
        if (!GecerliKdvOranlari.Contains(urun.KdvOrani)) hatalar.Add("KDV oranı 0, 1, 10 veya 20 olmalı.");
        if (urun.KritikStok < 0) hatalar.Add("Kritik stok negatif olamaz.");
        if (urun.KategoriId <= 0) hatalar.Add("Kategori seçilmeli.");

        int id = urun.Id;
        if (alisFiyati is < 0) hatalar.Add("Alış fiyatı negatif olamaz.");
        else if ((maliyetYetkisi || id == 0) && urun.AktifMi && (alisFiyati ?? (id == 0 ? 0 : (await _urunler.GetirAsync(id))?.AlisFiyati)) == 0)
            hatalar.Add("Alış fiyatı (maliyet) girilmeli.");
        if (await _urunler.VarMiAsync(x => x.UrunKodu == urun.UrunKodu && x.Id != id))
            hatalar.Add("Bu ürün kodu kullanılıyor.");

        if (hatalar.Count > 0) return IslemSonucu<Urun>.Hata(string.Join(Environment.NewLine, hatalar));

        if (id == 0)
        {
            if (alisFiyati is decimal ilk) urun.AlisFiyatiBelirle(ilk);
            await _urunler.EkleAsync(urun);
            await _urunler.KaydetAsync();
            await _log.YazAsync("Urun", urun.Id, "Ekle", yeniDeger: Ozet(urun));
            return IslemSonucu<Urun>.Basari(urun, $"{urun.Ad} eklendi.");
        }

        // GÜNCELLEME. Ekrandan gelen nesneyi doğrudan kaydetmiyoruz: O nesnedeki StokMiktari ekran açıldığı
        // andaki değerdir. Arada başka biri stok girişi yaptıysa eski stok yeni stoğun üzerine yazılırdı.
        // Bunun yerine veritabanındaki güncel kaydı alıp sadece kart bilgilerini (ad, fiyat, KDV...) kopyalıyoruz.
        // Stok bu metotta hiç değişmez; stok sadece StokGirisAsync, SayimAsync ve sevkiyatla değişir.
        var kayit = await _urunler.BulAsync(x => x.Id == id);
        if (kayit is null) return IslemSonucu<Urun>.Hata("Ürün bulunamadı.");

        string eskiOzet = Ozet(kayit);
        kayit.UrunKodu = urun.UrunKodu;
        kayit.Ad = urun.Ad;
        kayit.Birim = urun.Birim;
        kayit.ListeFiyati = urun.ListeFiyati;
        kayit.KdvOrani = urun.KdvOrani;
        kayit.KritikStok = urun.KritikStok;
        kayit.AktifMi = urun.AktifMi;
        kayit.KategoriId = urun.KategoriId;
        if (alisFiyati is decimal yeni) kayit.AlisFiyatiBelirle(yeni);

        _urunler.Guncelle(kayit);
        await _urunler.KaydetAsync();
        await _log.YazAsync("Urun", id, "Guncelle", eskiOzet, Ozet(kayit));
        return IslemSonucu<Urun>.Basari(kayit, "Ürün güncellendi.");
    }

    // Mevcut ürünün sadece alış fiyatını değiştirir. Muhasebe ürün kartının diğer bilgilerini değiştiremez, maliyeti buradan girer.
    public async Task<IslemSonucu<Urun>> AlisFiyatiKaydetAsync(int urunId, decimal alisFiyati)
    {
        if (!Oturum.YetkiVarMi(Yetki.KarGoruntule)) return IslemSonucu<Urun>.Hata(MaliyetYetkiMesaji);
        if (alisFiyati <= 0) return IslemSonucu<Urun>.Hata("Alış fiyatı sıfırdan büyük olmalı.");

        var kayit = await _urunler.BulAsync(x => x.Id == urunId);
        if (kayit is null) return IslemSonucu<Urun>.Hata("Ürün bulunamadı.");

        string eskiOzet = Ozet(kayit);
        kayit.AlisFiyatiBelirle(alisFiyati);
        _urunler.Guncelle(kayit);
        await _urunler.KaydetAsync();
        await _log.YazAsync("Urun", urunId, "Guncelle", eskiOzet, Ozet(kayit));
        return IslemSonucu<Urun>.Basari(kayit, "Alış fiyatı kaydedildi.");
    }

    // Silme (soft delete): Yanlış açılan ürün kartı içindir. Siparişte geçen veya stoğu olan ürün silinemez;
    // eski sipariş ve raporlarda adı görünmeye devam etsin diye o ürün pasif yapılır.
    public async Task<IslemSonucu<bool>> SilAsync(int urunId)
    {
        if (YetkiHatasi(Yetki.UrunDuzenle) is string yetkiHatasi) return IslemSonucu<bool>.Hata(yetkiHatasi);
        if (_siparisler is null || _ozelFiyatlar is null)
            throw new InvalidOperationException("Ürün silmek için sipariş ve özel fiyat depoları verilmeli.");

        var urun = await _urunler.BulAsync(x => x.Id == urunId);
        if (urun is null) return IslemSonucu<bool>.Hata("Ürün bulunamadı.");

        if (await _siparisler.VarMiAsync(s => s.Kalemler.Any(k => k.UrunId == urunId)))
            return IslemSonucu<bool>.Hata("Bu ürün siparişlerde kullanılmış, silinemez. Satışını durdurmak için Düzenle ekranından pasif yapın.");
        if (urun.StokMiktari > 0)
            return IslemSonucu<bool>.Hata($"Depoda {urun.StokMiktari} {urun.Birim} var. Önce sayımla stoğu sıfırlayın veya ürünü pasif yapın.");
        if (await _ozelFiyatlar.VarMiAsync(f => f.UrunId == urunId))
            return IslemSonucu<bool>.Hata("Bu ürün için bayiye özel fiyat tanımlı. Önce özel fiyatı silin.");

        _urunler.Sil(urun);
        await _urunler.KaydetAsync();
        await _log.YazAsync("Urun", urunId, "Sil", Ozet(urun));
        return IslemSonucu<bool>.Basari(true, $"{urun.Ad} silindi.");
    }

    // Ekrandan mal kabulü: Malı kimin getirdiği yazılmadan stok girilemez.
    // (Excel'den ilk stok yüklemesinde getiren kişi olmadığı için o doğrudan StokGirisAsync'i çağırır.)
    public async Task<IslemSonucu<Urun>> MalKabulAsync(int urunId, int miktar, string? teslimEden, string? aciklama, decimal? alisFiyati = null)
    {
        if (string.IsNullOrWhiteSpace(teslimEden)) return IslemSonucu<Urun>.Hata("Malı teslim eden kişiyi yazın.");
        return await StokGirisAsync(urunId, miktar, aciklama, alisFiyati, teslimEden.Trim());
    }

    // Mal kabulü: Depoya ürün geldi. Stok artar ve StokHareket tablosuna "Giriş" kaydı düşülür.
    // alisFiyati: Gelen malın birim alış fiyatı (KDV hariç). Verilirse ürünün ortalama maliyeti güncellenir.
    // Depo da faturadaki fiyatı yazar; ama oluşan ortalama ona mesajda gösterilmez.
    public async Task<IslemSonucu<Urun>> StokGirisAsync(int urunId, int miktar, string? aciklama, decimal? alisFiyati = null, string? teslimEden = null)
    {
        if (YetkiHatasi(Yetki.StokIslem) is string yetkiHatasi) return IslemSonucu<Urun>.Hata(yetkiHatasi);

        // "is not int kullaniciId": KullaniciId boşsa (giriş yoksa) hata ver; doluysa değerini kullaniciId'ye al.
        if (Oturum.KullaniciId is not int kullaniciId) return IslemSonucu<Urun>.Hata("Önce giriş yapın.");

        var urun = await _urunler.GetirAsync(urunId);
        if (urun is null) return IslemSonucu<Urun>.Hata("Ürün bulunamadı.");

        try
        {
            // Stoğu Urun sınıfının kendi metodu artırır (miktar 0 veya negatifse hata fırlatır).
            urun.StokGir(miktar, alisFiyati);
        }
        catch (IsKuraliException ex)
        {
            return IslemSonucu<Urun>.Hata(ex.Message);
        }

        // Hareket kaydı: Ne zaman, kim, kaç adet giriş yaptı?
        await _stokHareketleri.EkleAsync(new StokHareket
        {
            UrunId = urunId,
            Tarih = Simdi,
            HareketTipi = StokHareketTipi.Giris,
            Miktar = miktar,
            BirimMaliyet = alisFiyati,
            Aciklama = aciklama,
            TeslimEden = teslimEden,
            KullaniciId = kullaniciId
        });

        // İki repository aynı veritabanı bağlantısını (DbContext) paylaşır. Tek KaydetAsync ikisini birlikte yazar:
        // ya ikisi de kaydedilir ya hiçbiri (transaction). Stok artıp hareket kaydı eksik kalmaz.
        await _urunler.KaydetAsync();
        return IslemSonucu<Urun>.Basari(urun, $"{miktar} {urun.Birim} giriş yapıldı. Yeni stok: {urun.StokMiktari}." +
            (alisFiyati is null || !Oturum.YetkiVarMi(Yetki.KarGoruntule) ? "" : $" Ortalama alış fiyatı: {urun.AlisFiyati:N2} TL."));
    }

    // Stok sayımı: Depoda elle sayılan miktar sisteme girilir. Sistemdeki miktar sayılana eşitlenir.
    // Örnek: Sistem 100 diyor, depoda 97 sayıldı → fark -3. Stok 97 olur, "Sayım -3" hareketi yazılır.
    // Fark nereden çıkar? Kırılan, kaybolan, yanlış sayılan mal. Hareket kaydı sayesinde sonradan izlenebilir.
    public async Task<IslemSonucu<Urun>> SayimAsync(int urunId, int sayilanMiktar, string? aciklama)
    {
        if (YetkiHatasi(Yetki.StokIslem) is string yetkiHatasi) return IslemSonucu<Urun>.Hata(yetkiHatasi);
        if (Oturum.KullaniciId is not int kullaniciId) return IslemSonucu<Urun>.Hata("Önce giriş yapın.");

        // Depoda eksi sayıda mal olamaz.
        if (sayilanMiktar < 0) return IslemSonucu<Urun>.Hata("Sayılan miktar negatif olamaz.");

        var urun = await _urunler.GetirAsync(urunId);
        if (urun is null) return IslemSonucu<Urun>.Hata("Ürün bulunamadı.");

        int sistemdeki = urun.StokMiktari;
        // fark > 0: Depoda sistemden FAZLA mal var. fark < 0: EKSİK mal var.
        int fark = sayilanMiktar - sistemdeki;

        // Fark yoksa kayıt yazmaya gerek yok, sadece bilgi ver.
        if (fark == 0) return IslemSonucu<Urun>.Basari(urun, $"Sayım tutuyor, fark yok. Stok: {sistemdeki}.");

        // Stoğu sadece Urun sınıfının metotları değiştirebilir (kapsülleme).
        // Fazla varsa StokGir, eksik varsa StokDus. -fark: Eksi sayıyı artıya çevirir (-3 → 3).
        // StokDus burada hata fırlatmaz: Düşülen miktar en fazla mevcut stok kadar olur (sayılan ≥ 0).
        if (fark > 0) urun.StokGir(fark);
        else urun.StokDus(-fark);

        // Hareket kaydı. Miktar İŞARETLİ yazılır: +5 fazla çıktı, -3 eksik çıktı.
        await _stokHareketleri.EkleAsync(new StokHareket
        {
            UrunId = urunId,
            Tarih = Simdi,
            HareketTipi = StokHareketTipi.Sayim,
            Miktar = fark,
            Aciklama = string.IsNullOrWhiteSpace(aciklama)
                ? $"Sayım: sistem {sistemdeki}, sayılan {sayilanMiktar}"
                : $"Sayım: sistem {sistemdeki}, sayılan {sayilanMiktar}. {aciklama.Trim()}",
            KullaniciId = kullaniciId
        });

        // Tek KaydetAsync: Stok ve hareket birlikte yazılır (transaction).
        await _urunler.KaydetAsync();
        await _log.YazAsync("Urun", urunId, "Sayim", $"Stok {sistemdeki}", $"Stok {sayilanMiktar}");

        // "+5" / "-3" biçiminde göstermek için: fark > 0 ise başına + koy.
        string farkMetni = fark > 0 ? $"+{fark}" : fark.ToString();
        return IslemSonucu<Urun>.Basari(urun, $"Sayım kaydedildi. Fark: {farkMetni} {urun.Birim}. Yeni stok: {urun.StokMiktari}.");
    }

    private const string MaliyetYetkiMesaji = "Kayıtlı alış fiyatını sadece yönetici ve muhasebe değiştirebilir.";

    private static string Ozet(Urun u) =>
        $"{u.UrunKodu} | {u.Ad} | {u.ListeFiyati:N2} TL | Alış {u.AlisFiyati:N2} TL | KDV %{u.KdvOrani} | Kritik {u.KritikStok} | {(u.AktifMi ? "Aktif" : "Pasif")}";
}
