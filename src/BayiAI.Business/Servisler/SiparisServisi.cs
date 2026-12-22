using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Exceptions;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// Ekrandan gelen bir sipariş satırı: hangi üründen kaç adet.
// record: Sadece veri taşıyan, tek satırda tanımlanan küçük sınıf. new SiparisKalemGirdi(5, 10) diye oluşturulur.
public record SiparisKalemGirdi(int UrunId, int Miktar);

// Sipariş listesindeki bir satır (ekran için): Bayi adı ve fatura numarası da hazır gelir.
public record SiparisListeSatiri(int Id, string SiparisNo, DateTime Tarih, int BayiId, string Bayi,
                                 decimal AraToplam, decimal IskontoTutari, decimal KdvTutari, decimal GenelToplam,
                                 SiparisDurumu Durum, string DurumAdi, string? FaturaNo, string? Aciklama)
{
    // Sevkiyat bilgisi: Sevk edilmemiş siparişte boştur.
    public string? YolaCikaran { get; init; }      // Sevk işlemini yapan kullanıcı
    public string? Goturen { get; init; }          // Şoför veya kargo firması
    public DateTime? SevkTarihi { get; init; }
    public string? TeslimEden { get; init; }       // Teslimi kaydeden kullanıcı
    public DateTime? TeslimTarihi { get; init; }
}

// Siparişin bir kalemi (ekrandaki alt tablo ve yeni sipariş önizlemesi için).
public record SiparisKalemSatiri(int UrunId, string UrunKodu, string UrunAd, int Miktar, decimal BirimFiyat,
                                 decimal IskontoOrani, decimal Tutar, decimal KdvOrani, decimal KdvTutari, decimal SatirToplam,
                                 bool OzelFiyatli);

// Yeni sipariş penceresindeki önizleme: Kalemler, toplamlar ve risk durumu. Hiçbir şey kaydedilmez.
// RiskUyarisi doluysa sipariş bu haliyle kaydedilemez (risk limiti aşılıyor).
public record SiparisOnizleme(List<SiparisKalemSatiri> Kalemler, decimal AraToplam, decimal IskontoTutari,
                              decimal KdvTutari, decimal GenelToplam, decimal RiskLimiti, decimal MevcutRisk, string? RiskUyarisi);

// Sipariş işlemleri: oluşturma, onaylama, iptal, listeleme.
// İş kuralları:
//  1) Pasif bayiye ve pasif ürüne sipariş girilemez.
//  2) Bayinin iskonto oranı her kaleme otomatik uygulanır.
//  3) Risk limiti: Bayinin borcu + açık siparişleri + yeni sipariş, risk limitini geçemez.
//  4) Onay anında stok yeterli olmalı (stok, sevkiyatta düşülecek).
//  5) Durum geçişleri Siparis sınıfının kendi DurumDegistir() metodunda denetlenir.
public class SiparisServisi : ServisBase
{
    private readonly ISiparisRepository _siparisler;   // Kalemleriyle getirebilmek için özel depo
    private readonly IRepository<Bayi> _bayiler;
    private readonly IRepository<Urun> _urunler;
    private readonly IRepository<CariHareket> _cariHareketler;   // Bayinin borcunu hesaplamak için
    private readonly IRepository<Fatura> _faturalar;              // Hangi siparişin faturası kesilmiş, bilmek için
    private readonly NumaraServisi _numara;
    private readonly IslemLogServisi _log;
    private readonly IRepository<BayiOzelFiyat>? _ozelFiyatlar;  // Bayiye özel fiyatlar (isteğe bağlı)
    private readonly IRepository<Sevkiyat>? _sevkiyatlar;        // Kim yola çıkardı, kim götürdü (isteğe bağlı)
    private readonly IRepository<Kullanici>? _kullanicilar;

    public SiparisServisi(ISiparisRepository siparisler, IRepository<Bayi> bayiler, IRepository<Urun> urunler,
                          IRepository<CariHareket> cariHareketler, IRepository<Fatura> faturalar,
                          NumaraServisi numara, IslemLogServisi log,
                          OturumBilgisi oturum, TimeProvider? saat = null,
                          IRepository<BayiOzelFiyat>? ozelFiyatlar = null,
                          IRepository<Sevkiyat>? sevkiyatlar = null, IRepository<Kullanici>? kullanicilar = null)
        : base(oturum, saat)
    {
        _siparisler = siparisler;
        _bayiler = bayiler;
        _urunler = urunler;
        _cariHareketler = cariHareketler;
        _faturalar = faturalar;
        _numara = numara;
        _log = log;
        _ozelFiyatlar = ozelFiyatlar;
        _sevkiyatlar = sevkiyatlar;
        _kullanicilar = kullanicilar;
    }

    // Yeni sipariş oluşturur. Başarılıysa sipariş "Beklemede" durumunda kaydedilir.
    public async Task<IslemSonucu<Siparis>> OlusturAsync(int bayiId, List<SiparisKalemGirdi> kalemler, string? aciklama = null)
    {
        if (YetkiHatasi(Yetki.SiparisGir) is string yetkiHatasi) return IslemSonucu<Siparis>.Hata(yetkiHatasi);
        if (Oturum.KullaniciId is not int kullaniciId) return IslemSonucu<Siparis>.Hata("Önce giriş yapın.");
        if (kalemler.Count == 0) return IslemSonucu<Siparis>.Hata("Siparişe en az bir ürün eklenmeli.");

        var (siparis, bayi, hata) = await SiparisHazirlaAsync(bayiId, kalemler, kullaniciId, aciklama);
        if (hata is not null) return IslemSonucu<Siparis>.Hata(hata);

        try
        {
            // Risk kontrolü. Limit aşılırsa RiskLimitiAsildiException fırlatır.
            await RiskKontrolAsync(bayi!, siparis!.GenelToplam, haricSiparisId: 0);
        }
        // RiskLimitiAsildiException da IsKuraliException'dan türediği için bu catch onu da yakalar (çok biçimlilik).
        catch (IsKuraliException ex)
        {
            return IslemSonucu<Siparis>.Hata(ex.Message);
        }

        // Numarayı kontroller bittikten sonra alıyoruz; reddedilen sipariş numara harcamasın.
        siparis.SiparisNo = await _numara.SonrakiAsync(NumaraServisi.Siparis);

        await _siparisler.EkleAsync(siparis);
        await _siparisler.KaydetAsync();   // Sipariş ve tüm kalemleri tek seferde yazılır.
        await _log.YazAsync("Siparis", siparis.Id, "Ekle", yeniDeger: Ozet(siparis));

        return IslemSonucu<Siparis>.Basari(siparis, $"{siparis.SiparisNo} numaralı sipariş oluşturuldu. Tutar: {siparis.GenelToplam:N2} TL.");
    }

    // Onay bekleyen siparişi düzenler: Ürünler, miktarlar ve açıklama değişebilir; bayi ve sipariş numarası değişmez.
    // Fiyat, iskonto ve KDV güncel değerlerle yeniden hesaplanır, risk limiti tekrar kontrol edilir.
    public async Task<IslemSonucu<Siparis>> GuncelleAsync(int siparisId, List<SiparisKalemGirdi> kalemler, string? aciklama = null)
    {
        if (YetkiHatasi(Yetki.SiparisGir) is string yetkiHatasi) return IslemSonucu<Siparis>.Hata(yetkiHatasi);
        if (Oturum.KullaniciId is not int kullaniciId) return IslemSonucu<Siparis>.Hata("Önce giriş yapın.");
        if (kalemler.Count == 0) return IslemSonucu<Siparis>.Hata("Siparişte en az bir ürün olmalı.");

        var siparis = await _siparisler.KalemleriyleGetirAsync(siparisId);
        if (siparis is null) return IslemSonucu<Siparis>.Hata("Sipariş bulunamadı.");
        if (siparis.Durum != SiparisDurumu.Beklemede)
            return IslemSonucu<Siparis>.Hata($"Sadece onay bekleyen sipariş düzenlenir. Siparişin durumu: {siparis.Durum.Adi()}.");

        // Yeni hali önce ayrı bir taslakta kurulur. Hata çıkarsa asıl siparişe hiç dokunulmamış olur.
        var (taslak, bayi, hata) = await SiparisHazirlaAsync(siparis.BayiId, kalemler, kullaniciId, aciklama);
        if (hata is not null) return IslemSonucu<Siparis>.Hata(hata);

        string eskiOzet = Ozet(siparis);
        try
        {
            // Siparişin eski tutarı riske katılmaz, yerine yeni tutarı sayılır.
            await RiskKontrolAsync(bayi!, taslak!.GenelToplam, haricSiparisId: siparis.Id);
            siparis.KalemleriDegistir(taslak.Kalemler);
        }
        catch (IsKuraliException ex)
        {
            return IslemSonucu<Siparis>.Hata(ex.Message);
        }
        siparis.Aciklama = taslak.Aciklama;

        await _siparisler.KaydetAsync();
        await _log.YazAsync("Siparis", siparis.Id, "Guncelle", eskiOzet, Ozet(siparis));
        return IslemSonucu<Siparis>.Basari(siparis, $"{siparis.SiparisNo} güncellendi. Yeni tutar: {siparis.GenelToplam:N2} TL.");
    }

    // Yeni sipariş penceresi için: Kalemlerin fiyatını, iskontosunu, toplamları ve riski hesaplar ama KAYDETMEZ.
    // Kullanıcı her ürün eklediğinde çağrılır; kaydedince aynı kurallar OlusturAsync'te tekrar uygulanır.
    // haricSiparisId: Düzenlenen siparişin Id'si; eski tutarı riske ikinci kez katılmasın diye. Yeni siparişte 0.
    public async Task<IslemSonucu<SiparisOnizleme>> OnizlemeAsync(int bayiId, List<SiparisKalemGirdi> kalemler, int haricSiparisId = 0)
    {
        if (YetkiHatasi(Yetki.SiparisGir) is string yetkiHatasi) return IslemSonucu<SiparisOnizleme>.Hata(yetkiHatasi);

        var (siparis, bayi, hata) = await SiparisHazirlaAsync(bayiId, kalemler, Oturum.KullaniciId ?? 0, null);
        if (hata is not null) return IslemSonucu<SiparisOnizleme>.Hata(hata);

        decimal mevcutRisk = await RiskHesaplaAsync(bayi!, 0, haricSiparisId);
        decimal toplamRisk = mevcutRisk + siparis!.GenelToplam;
        string? uyari = bayi!.RiskLimiti > 0 && toplamRisk > bayi.RiskLimiti
            ? new RiskLimitiAsildiException(bayi.Unvan, toplamRisk, bayi.RiskLimiti).Message
            : null;

        return IslemSonucu<SiparisOnizleme>.Basari(new SiparisOnizleme(
            siparis.Kalemler.Select(KalemSatiri).ToList(),
            siparis.AraToplam, siparis.IskontoTutari, siparis.KdvTutari, siparis.GenelToplam,
            bayi.RiskLimiti, mevcutRisk, uyari));
    }

    // Sipariş listesi ekranı için: Bayi adı ve fatura numarasıyla. Tarihler dahil (iki gün de).
    public async Task<IslemSonucu<List<SiparisListeSatiri>>> ListeSatirlariAsync(SiparisDurumu? durum = null,
                                                                                 DateTime? baslangic = null, DateTime? bitis = null)
    {
        if (!Oturum.YetkiVarMi(Yetki.SiparisGir) && !Oturum.YetkiVarMi(Yetki.SiparisOnayla) &&
            !Oturum.YetkiVarMi(Yetki.Sevkiyat) && !Oturum.YetkiVarMi(Yetki.Fatura))
            return IslemSonucu<List<SiparisListeSatiri>>.Hata("Bu işlem için yetkiniz yok.");

        DateTime? bas = baslangic?.Date, sonrakiGun = bitis?.Date.AddDays(1);
        var siparisler = await _siparisler.ListeleAsync(x =>
            (durum == null || x.Durum == durum) &&
            (bas == null || x.SiparisTarihi >= bas) &&
            (sonrakiGun == null || x.SiparisTarihi < sonrakiGun));

        var unvanlar = (await _bayiler.ListeleAsync()).ToDictionary(b => b.Id, b => b.Unvan);
        var idler = siparisler.Select(s => s.Id).ToList();
        var faturaNolari = (await _faturalar.ListeleAsync(f => idler.Contains(f.SiparisId)))
                           .GroupBy(f => f.SiparisId).ToDictionary(g => g.Key, g => g.First().FaturaNo);

        var sevkiyatlar = _sevkiyatlar is null
            ? new Dictionary<int, Sevkiyat>()
            : (await _sevkiyatlar.ListeleAsync(x => idler.Contains(x.SiparisId))).GroupBy(x => x.SiparisId).ToDictionary(g => g.Key, g => g.First());
        var kisiler = _kullanicilar is null || sevkiyatlar.Count == 0
            ? new Dictionary<int, string>()
            : (await _kullanicilar.ListeleAsync()).ToDictionary(k => k.Id, k => k.AdSoyad);
        string? Ad(int? id) => id is int k ? kisiler.GetValueOrDefault(k, $"Kullanıcı {k}") : null;

        var liste = siparisler
            .OrderByDescending(s => s.SiparisTarihi).ThenByDescending(s => s.Id)
            .Select(s => (s, sevk: sevkiyatlar.GetValueOrDefault(s.Id)))
            .Select(x => { var (s, sevk) = x; return new SiparisListeSatiri(s.Id, s.SiparisNo, s.SiparisTarihi, s.BayiId,
                                                unvanlar.GetValueOrDefault(s.BayiId, $"Bayi {s.BayiId}"),
                                                s.AraToplam, s.IskontoTutari, s.KdvTutari, s.GenelToplam,
                                                s.Durum, DurumAdi(s.Durum), faturaNolari.GetValueOrDefault(s.Id), s.Aciklama)
            {
                YolaCikaran = Ad(sevk?.SevkEdenId),
                Goturen = sevk?.GoturenAdi,
                SevkTarihi = sevk?.SevkTarihi,
                TeslimEden = Ad(sevk?.TeslimEdenId),
                TeslimTarihi = sevk?.TeslimTarihi
            }; })
            .ToList();
        return IslemSonucu<List<SiparisListeSatiri>>.Basari(liste);
    }

    // Bir siparişin kalemleri (ekrandaki alt tablo).
    public async Task<IslemSonucu<List<SiparisKalemSatiri>>> KalemleriAsync(int siparisId)
    {
        if (!Oturum.YetkiVarMi(Yetki.SiparisGir) && !Oturum.YetkiVarMi(Yetki.SiparisOnayla) &&
            !Oturum.YetkiVarMi(Yetki.Sevkiyat) && !Oturum.YetkiVarMi(Yetki.Fatura))
            return IslemSonucu<List<SiparisKalemSatiri>>.Hata("Bu işlem için yetkiniz yok.");

        var siparis = await _siparisler.KalemleriyleGetirAsync(siparisId);
        if (siparis is null) return IslemSonucu<List<SiparisKalemSatiri>>.Hata("Sipariş bulunamadı.");
        return IslemSonucu<List<SiparisKalemSatiri>>.Basari(siparis.Kalemler.Select(KalemSatiri).ToList());
    }

    // Ekranda görünecek Türkçe durum adı.
    public static string DurumAdi(SiparisDurumu durum) => durum.Adi();

    // Beklemedeki siparişi onaylar. Onay anında stok ve risk tekrar kontrol edilir,
    // çünkü sipariş girildikten sonra stok azalmış veya bayinin borcu artmış olabilir.
    public async Task<IslemSonucu<Siparis>> OnaylaAsync(int siparisId)
    {
        if (YetkiHatasi(Yetki.SiparisOnayla) is string yetkiHatasi) return IslemSonucu<Siparis>.Hata(yetkiHatasi);

        var siparis = await _siparisler.KalemleriyleGetirAsync(siparisId);
        if (siparis is null) return IslemSonucu<Siparis>.Hata("Sipariş bulunamadı.");
        if (siparis.Bayi is null) return IslemSonucu<Siparis>.Hata("Siparişin bayisi bulunamadı.");

        // Durum kontrolü en başta: Zaten onaylı / sevk edilmiş / iptal siparişte "stok yetersiz" gibi alakasız bir hata görünmesin.
        if (siparis.Durum != SiparisDurumu.Beklemede)
            return IslemSonucu<Siparis>.Hata($"Sadece onay bekleyen sipariş onaylanır. Siparişin durumu: {siparis.Durum.Adi()}.");

        try
        {
            // Her kalem için depoda yeterli ürün var mı?
            foreach (var kalem in siparis.Kalemler)
            {
                // kalem.Urun! → "!" : Burada null olmadığını biliyoruz (KalemleriyleGetirAsync ürünü de getirdi).
                var urun = kalem.Urun!;
                if (urun.StokMiktari < kalem.Miktar)
                    throw new YetersizStokException(urun.Ad, urun.StokMiktari, kalem.Miktar);
            }

            // Bu siparişin kendisini "açık siparişler" toplamına iki kez saymamak için Id'sini hariç tutuyoruz.
            await RiskKontrolAsync(siparis.Bayi, siparis.GenelToplam, haricSiparisId: siparis.Id);

            // Geçiş kuralı Siparis sınıfında: sadece Beklemede → Onaylandi olabilir, değilse hata fırlatır.
            siparis.DurumDegistir(SiparisDurumu.Onaylandi);
        }
        catch (IsKuraliException ex)
        {
            return IslemSonucu<Siparis>.Hata(ex.Message);
        }

        await _siparisler.KaydetAsync();
        await _log.YazAsync("Siparis", siparis.Id, "Onayla", yeniDeger: Ozet(siparis));
        return IslemSonucu<Siparis>.Basari(siparis, $"{siparis.SiparisNo} onaylandı.");
    }

    // Siparişi iptal eder. Sevk edilmiş sipariş iptal edilemez (kural Siparis.DurumDegistir içinde).
    public async Task<IslemSonucu<Siparis>> IptalEtAsync(int siparisId)
    {
        if (YetkiHatasi(Yetki.SiparisOnayla) is string yetkiHatasi) return IslemSonucu<Siparis>.Hata(yetkiHatasi);

        var siparis = await _siparisler.GetirAsync(siparisId);
        if (siparis is null) return IslemSonucu<Siparis>.Hata("Sipariş bulunamadı.");

        var eskiDurum = siparis.Durum;
        try
        {
            siparis.DurumDegistir(SiparisDurumu.Iptal);
        }
        catch (IsKuraliException ex)
        {
            return IslemSonucu<Siparis>.Hata(ex.Message);
        }

        await _siparisler.KaydetAsync();
        await _log.YazAsync("Siparis", siparis.Id, "Iptal", eskiDeger: eskiDurum.ToString(), yeniDeger: siparis.Durum.ToString());
        return IslemSonucu<Siparis>.Basari(siparis, $"{siparis.SiparisNo} iptal edildi.");
    }

    // Sipariş listesi. durum ve bayiId isteğe bağlı filtrelerdir.
    public async Task<IslemSonucu<List<Siparis>>> ListeleAsync(SiparisDurumu? durum = null, int? bayiId = null)
    {
        // Sipariş giren, onaylayan veya sevk eden kişi listeyi görebilir.
        if (!Oturum.YetkiVarMi(Yetki.SiparisGir) && !Oturum.YetkiVarMi(Yetki.SiparisOnayla) && !Oturum.YetkiVarMi(Yetki.Sevkiyat))
            return IslemSonucu<List<Siparis>>.Hata("Bu işlem için yetkiniz yok.");

        var liste = await _siparisler.ListeleAsync(x =>
            (durum == null || x.Durum == durum) &&
            (bayiId == null || x.BayiId == bayiId));

        // OrderByDescending: En yeni sipariş en üstte.
        return IslemSonucu<List<Siparis>>.Basari(liste.OrderByDescending(x => x.SiparisTarihi).ToList());
    }

    // Siparişi bellekte kurar (kaydetmez): Bayi ve ürün kontrolleri, özel fiyat / iskonto, toplamlar.
    // Hata varsa üçüncü değer dolu döner. OlusturAsync ve OnizlemeAsync aynı kuralları kullansın diye tek yerde.
    private async Task<(Siparis? Siparis, Bayi? Bayi, string? Hata)> SiparisHazirlaAsync(
        int bayiId, List<SiparisKalemGirdi> kalemler, int kullaniciId, string? aciklama)
    {
        var bayi = await _bayiler.GetirAsync(bayiId);
        if (bayi is null) return (null, null, "Bayi bulunamadı.");
        if (!bayi.AktifMi) return (null, null, $"{bayi.Unvan} pasif durumda, sipariş girilemez.");

        var siparis = new Siparis
        {
            BayiId = bayiId,
            KullaniciId = kullaniciId,
            SiparisTarihi = Simdi,
            Aciklama = string.IsNullOrWhiteSpace(aciklama) ? null : aciklama.Trim()
        };

        // Bayiye özel fiyatlar: UrunId -> Fiyat. Özel fiyatlı üründe iskonto ayrıca uygulanmaz,
        // çünkü özel fiyat zaten pazarlıkla belirlenmiş net fiyattır.
        var ozelFiyatlar = _ozelFiyatlar is null
            ? new Dictionary<int, decimal>()
            : (await _ozelFiyatlar.ListeleAsync(x => x.BayiId == bayiId)).ToDictionary(x => x.UrunId, x => x.Fiyat);

        try
        {
            foreach (var girdi in kalemler)
            {
                // GetirAsync takip eden (tracking) bir nesne döner; EF bu ürünü yeniden eklemeye çalışmaz.
                var urun = await _urunler.GetirAsync(girdi.UrunId);
                if (urun is null) return (null, null, $"{girdi.UrunId} numaralı ürün bulunamadı.");
                if (!urun.AktifMi) return (null, null, $"'{urun.Ad}' satışa kapalı.");

                // Kalemi siparişin KENDİ metodu ekler: miktar kontrolü, aynı ürün kontrolü ve
                // toplam hesabı orada (kapsülleme). İskonto oranını bayi kartından alıyoruz.
                if (ozelFiyatlar.TryGetValue(urun.Id, out var ozelFiyat))
                    siparis.KalemEkle(urun, girdi.Miktar, 0, ozelFiyat);
                else
                    siparis.KalemEkle(urun, girdi.Miktar, bayi.IskontoOrani);
            }
        }
        catch (IsKuraliException ex)
        {
            return (null, null, ex.Message);
        }

        return (siparis, bayi, null);
    }

    private static SiparisKalemSatiri KalemSatiri(SiparisKalemi k) =>
        new(k.UrunId, k.Urun?.UrunKodu ?? "", k.Urun?.Ad ?? $"Ürün {k.UrunId}", k.Miktar, k.BirimFiyat, k.IskontoOrani,
            k.IskontoluTutar, k.KdvOrani, k.KdvTutari, k.IskontoluTutar + k.KdvTutari,
            OzelFiyatli: k.Urun is not null && k.BirimFiyat != k.Urun.ListeFiyati);

    // RİSK KONTROLÜ
    // Bayinin toplam riski = cari bakiyesi + faturası henüz kesilmemiş siparişleri + yeni tutar.
    //  - Cari bakiye: Faturası kesilmiş borçlar eksi tahsilatlar (CariHareket tablosu).
    //  - Faturasız siparişler: Beklemede, Onaylandı ve faturası kesilmemiş SevkEdildi/TeslimEdildi siparişler.
    //    Faturası kesilen sipariş zaten cari bakiyede olduğu için tekrar sayılmaz (çift sayım olmaz).
    //  - İptal edilen siparişler hiç sayılmaz.
    // Risk limiti 0 ise "limit tanımlanmamış" kabul edilir ve kontrol yapılmaz.
    // private: Sadece bu sınıfın içinden çağrılır, ekran bu metodu göremez.
    private async Task RiskKontrolAsync(Bayi bayi, decimal yeniTutar, int haricSiparisId)
    {
        if (bayi.RiskLimiti <= 0) return;

        decimal toplamRisk = await RiskHesaplaAsync(bayi, yeniTutar, haricSiparisId);
        if (toplamRisk > bayi.RiskLimiti)
            throw new RiskLimitiAsildiException(bayi.Unvan, toplamRisk, bayi.RiskLimiti);
    }

    // Bayinin toplam riski (açıklama yukarıda). Limit kontrolü yapmaz, sadece hesaplar.
    private async Task<decimal> RiskHesaplaAsync(Bayi bayi, decimal yeniTutar, int haricSiparisId)
    {

        // Bakiye = Toplam borç - toplam alacak. SQL: SELECT SUM(Borc - Alacak) FROM CariHareket WHERE BayiId = ...
        var hareketler = await _cariHareketler.ListeleAsync(x => x.BayiId == bayi.Id);
        decimal bakiye = hareketler.Sum(x => x.Borc - x.Alacak);

        // Bu bayinin faturası kesilmiş siparişlerinin Id'leri.
        // HashSet: "Bu Id listede var mı?" sorusunu çok hızlı cevaplar.
        var faturalar = await _faturalar.ListeleAsync(x => x.BayiId == bayi.Id);
        var faturaliSiparisIdleri = faturalar.Select(x => x.SiparisId).ToHashSet();

        // Bayinin iptal olmayan diğer siparişleri. (haricSiparisId: Onayda siparişin kendisini iki kez saymamak için.)
        var siparisler = await _siparisler.ListeleAsync(x => x.BayiId == bayi.Id && x.Id != haricSiparisId &&
                                                            x.Durum != SiparisDurumu.Iptal);

        // Bunlardan faturası kesilmemiş olanların toplamı. !Contains: "listede YOKSA" demek.
        decimal acikToplam = siparisler.Where(x => !faturaliSiparisIdleri.Contains(x.Id)).Sum(x => x.GenelToplam);

        return bakiye + acikToplam + yeniTutar;
    }

    private static string Ozet(Siparis s) =>
        $"{s.SiparisNo} | Bayi {s.BayiId} | {s.Kalemler.Count} kalem | {s.GenelToplam:N2} TL | {s.Durum}";
}
