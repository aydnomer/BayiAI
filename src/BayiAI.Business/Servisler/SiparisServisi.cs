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

    public SiparisServisi(ISiparisRepository siparisler, IRepository<Bayi> bayiler, IRepository<Urun> urunler,
                          IRepository<CariHareket> cariHareketler, IRepository<Fatura> faturalar,
                          NumaraServisi numara, IslemLogServisi log,
                          OturumBilgisi oturum, TimeProvider? saat = null)
        : base(oturum, saat)
    {
        _siparisler = siparisler;
        _bayiler = bayiler;
        _urunler = urunler;
        _cariHareketler = cariHareketler;
        _faturalar = faturalar;
        _numara = numara;
        _log = log;
    }

    // Yeni sipariş oluşturur. Başarılıysa sipariş "Beklemede" durumunda kaydedilir.
    public async Task<IslemSonucu<Siparis>> OlusturAsync(int bayiId, List<SiparisKalemGirdi> kalemler, string? aciklama = null)
    {
        if (YetkiHatasi(Yetki.SiparisGir) is string yetkiHatasi) return IslemSonucu<Siparis>.Hata(yetkiHatasi);
        if (Oturum.KullaniciId is not int kullaniciId) return IslemSonucu<Siparis>.Hata("Önce giriş yapın.");
        if (kalemler.Count == 0) return IslemSonucu<Siparis>.Hata("Siparişe en az bir ürün eklenmeli.");

        var bayi = await _bayiler.GetirAsync(bayiId);
        if (bayi is null) return IslemSonucu<Siparis>.Hata("Bayi bulunamadı.");
        if (!bayi.AktifMi) return IslemSonucu<Siparis>.Hata($"{bayi.Unvan} pasif durumda, sipariş girilemez.");

        var siparis = new Siparis
        {
            BayiId = bayiId,
            KullaniciId = kullaniciId,
            SiparisTarihi = Simdi,
            Aciklama = aciklama
        };

        try
        {
            foreach (var girdi in kalemler)
            {
                // GetirAsync takip eden (tracking) bir nesne döner; EF bu ürünü yeniden eklemeye çalışmaz.
                var urun = await _urunler.GetirAsync(girdi.UrunId);
                if (urun is null) return IslemSonucu<Siparis>.Hata($"{girdi.UrunId} numaralı ürün bulunamadı.");
                if (!urun.AktifMi) return IslemSonucu<Siparis>.Hata($"'{urun.Ad}' satışa kapalı.");

                // Kalemi siparişin KENDİ metodu ekler: miktar kontrolü, aynı ürün kontrolü ve
                // toplam hesabı orada (kapsülleme). İskonto oranını bayi kartından alıyoruz.
                siparis.KalemEkle(urun, girdi.Miktar, bayi.IskontoOrani);
            }

            // Risk kontrolü. Limit aşılırsa RiskLimitiAsildiException fırlatır.
            await RiskKontrolAsync(bayi, siparis.GenelToplam, haricSiparisId: 0);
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

    // Beklemedeki siparişi onaylar. Onay anında stok ve risk tekrar kontrol edilir,
    // çünkü sipariş girildikten sonra stok azalmış veya bayinin borcu artmış olabilir.
    public async Task<IslemSonucu<Siparis>> OnaylaAsync(int siparisId)
    {
        if (YetkiHatasi(Yetki.SiparisOnayla) is string yetkiHatasi) return IslemSonucu<Siparis>.Hata(yetkiHatasi);

        var siparis = await _siparisler.KalemleriyleGetirAsync(siparisId);
        if (siparis is null) return IslemSonucu<Siparis>.Hata("Sipariş bulunamadı.");
        if (siparis.Bayi is null) return IslemSonucu<Siparis>.Hata("Siparişin bayisi bulunamadı.");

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

        decimal toplamRisk = bakiye + acikToplam + yeniTutar;
        if (toplamRisk > bayi.RiskLimiti)
            throw new RiskLimitiAsildiException(bayi.Unvan, toplamRisk, bayi.RiskLimiti);
    }

    private static string Ozet(Siparis s) =>
        $"{s.SiparisNo} | Bayi {s.BayiId} | {s.Kalemler.Count} kalem | {s.GenelToplam:N2} TL | {s.Durum}";
}
