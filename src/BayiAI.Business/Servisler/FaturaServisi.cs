using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Exceptions;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// Fatura işlemleri.
// İş kuralları:
//  1) Sadece sevk edilmiş (veya teslim edilmiş) siparişe fatura kesilir.
//  2) Bir siparişe yalnızca bir fatura kesilir.
//  3) Fatura kesilince bayinin cari hesabına fatura tutarı kadar BORÇ yazılır.
//  4) Vade günü firma ayarlarından gelir; ayar yoksa 30 gün.
//  5) İptal edilen faturanın cari borcu da silinir; sipariş yeniden faturalanabilir.
// Fatura listesindeki bir satır (ekran için). GecikmeGun: Vadesi geçmişse kaç gün geçti (yoksa 0).
public record FaturaListeSatiri(int Id, string FaturaNo, DateTime FaturaTarihi, DateTime VadeTarihi, int BayiId, string Bayi,
                                string SiparisNo, decimal AraToplam, decimal KdvTutari, decimal GenelToplam, int GecikmeGun);

// Fatura çıktısı için gereken her şey (firma, bayi, kalemler, tutarlar).
public record FaturaKalemSatiri(string UrunKodu, string UrunAd, string Birim, int Miktar, decimal BirimFiyat,
                                decimal IskontoOrani, decimal KdvOrani, decimal Tutar);

public record FaturaYazdirmaVerisi(string FaturaNo, DateTime FaturaTarihi, DateTime VadeTarihi, string SiparisNo,
                                   string FirmaUnvan, string? FirmaVergiNo, string? FirmaVergiDairesi, string? FirmaAdres,
                                   string? FirmaTelefon, byte[]? Logo,
                                   string BayiUnvan, string BayiVergiNo, string? BayiVergiDairesi, string? BayiAdres,
                                   List<FaturaKalemSatiri> Kalemler, decimal AraToplam, decimal KdvTutari, decimal GenelToplam);

public class FaturaServisi : ServisBase
{
    // Firma ayarı hiç girilmemişse kullanılacak vade.
    public const int VarsayilanVadeGun = 30;

    private readonly ISiparisRepository _siparisler;
    private readonly IRepository<Fatura> _faturalar;
    private readonly IRepository<CariHareket> _cariHareketler;
    private readonly IRepository<FirmaAyar> _ayarlar;
    private readonly NumaraServisi _numara;
    private readonly IslemLogServisi _log;
    private readonly IRepository<Bayi>? _bayiler;   // Listede bayi adı için (isteğe bağlı)

    public FaturaServisi(ISiparisRepository siparisler, IRepository<Fatura> faturalar,
                         IRepository<CariHareket> cariHareketler, IRepository<FirmaAyar> ayarlar,
                         NumaraServisi numara, IslemLogServisi log, OturumBilgisi oturum, TimeProvider? saat = null,
                         IRepository<Bayi>? bayiler = null)
        : base(oturum, saat)
    {
        _siparisler = siparisler;
        _faturalar = faturalar;
        _cariHareketler = cariHareketler;
        _ayarlar = ayarlar;
        _numara = numara;
        _log = log;
        _bayiler = bayiler;
    }

    // Siparişten fatura keser ve cariye borç yazar.
    public async Task<IslemSonucu<Fatura>> KesAsync(int siparisId)
    {
        if (YetkiHatasi(Yetki.Fatura) is string yetkiHatasi) return IslemSonucu<Fatura>.Hata(yetkiHatasi);

        var siparis = await _siparisler.KalemleriyleGetirAsync(siparisId);
        if (siparis is null) return IslemSonucu<Fatura>.Hata("Sipariş bulunamadı.");

        if (siparis.Durum != SiparisDurumu.SevkEdildi && siparis.Durum != SiparisDurumu.TeslimEdildi)
            return IslemSonucu<Fatura>.Hata($"Sadece sevk edilmiş siparişe fatura kesilir. Siparişin durumu: {siparis.Durum.Adi()}.");

        if (await _faturalar.VarMiAsync(x => x.SiparisId == siparisId))
            return IslemSonucu<Fatura>.Hata($"{siparis.SiparisNo} için zaten fatura kesilmiş.");

        // Firma ayarı tek satırdır. Hiç yoksa (null) varsayılan 30 gün.
        // ?. : ayar null ise hata vermeden null döner. ?? : null ise sağdakini kullan.
        var ayar = await _ayarlar.BulAsync(x => true);
        int vadeGun = ayar?.VarsayilanVadeGun ?? VarsayilanVadeGun;

        Fatura fatura;
        try
        {
            // Numarayı kontrollerden sonra alıyoruz; hata olursa numara boşa harcanmasın.
            string faturaNo = await _numara.SonrakiAsync(NumaraServisi.Fatura);

            // Fatura, tutarlarını siparişten kopyalar (Fatura sınıfının kendi fabrika metodu).
            fatura = Fatura.SiparistenOlustur(siparis, faturaNo, vadeGun);
        }
        catch (IsKuraliException ex)
        {
            return IslemSonucu<Fatura>.Hata(ex.Message);
        }

        // ÇOK BİÇİMLİLİK: ICariIslem arayüzü. FaturaIslemi borç, TahsilatIslemi alacak yazar.
        // Burada sadece "HareketOlustur" diyoruz; hangi tarafa yazılacağını işlemin kendisi bilir.
        ICariIslem islem = new FaturaIslemi(fatura);
        await _cariHareketler.EkleAsync(islem.HareketOlustur());

        await _faturalar.EkleAsync(fatura);
        await _faturalar.KaydetAsync();   // Fatura ve cari hareket birlikte yazılır.
        await _log.YazAsync("Fatura", fatura.Id, "Ekle", yeniDeger: Ozet(fatura));

        return IslemSonucu<Fatura>.Basari(fatura, $"{fatura.FaturaNo} kesildi. Tutar: {fatura.GenelToplam:N2} TL, vade: {fatura.VadeTarihi:dd.MM.yyyy}.");
    }

    // Faturayı iptal eder. Kayıt veritabanından gerçekten silinmez (soft delete), işlem loguna yazılır.
    // Faturanın cariye yazdığı borç da aynı anda kalkar; sipariş tekrar "faturasız" olur ve yeniden fatura kesilebilir.
    public async Task<IslemSonucu<Fatura>> IptalEtAsync(int faturaId)
    {
        if (YetkiHatasi(Yetki.Fatura) is string yetkiHatasi) return IslemSonucu<Fatura>.Hata(yetkiHatasi);

        var fatura = await _faturalar.GetirAsync(faturaId);
        if (fatura is null) return IslemSonucu<Fatura>.Hata("Fatura bulunamadı veya daha önce iptal edilmiş.");

        var hareketIdleri = (await _cariHareketler.ListeleAsync(x => x.FaturaId == faturaId)).Select(x => x.Id).ToList();
        foreach (int id in hareketIdleri)
            if (await _cariHareketler.GetirAsync(id) is CariHareket hareket) _cariHareketler.Sil(hareket);

        _faturalar.Sil(fatura);
        await _faturalar.KaydetAsync();   // Fatura ve cari hareket birlikte kapanır.
        await _log.YazAsync("Fatura", fatura.Id, "Iptal", eskiDeger: Ozet(fatura));

        decimal bakiye = (await _cariHareketler.ListeleAsync(x => x.BayiId == fatura.BayiId)).Sum(x => x.Borc - x.Alacak);
        return IslemSonucu<Fatura>.Basari(fatura, $"{fatura.FaturaNo} iptal edildi. Bayinin güncel bakiyesi: {bakiye:N2} TL.");
    }

    // Fatura listesi. bayiId verilirse sadece o bayinin faturaları.
    public async Task<IslemSonucu<List<Fatura>>> ListeleAsync(int? bayiId = null)
    {
        if (!Oturum.YetkiVarMi(Yetki.Fatura) && !Oturum.YetkiVarMi(Yetki.CariGoruntule))
            return IslemSonucu<List<Fatura>>.Hata("Bu işlem için yetkiniz yok.");

        var liste = await _faturalar.ListeleAsync(x => bayiId == null || x.BayiId == bayiId);
        return IslemSonucu<List<Fatura>>.Basari(liste.OrderByDescending(x => x.FaturaTarihi).ToList());
    }

    // Fatura listesi ekranı için: Bayi adı, sipariş numarası ve gecikme günüyle. Tarihler dahil.
    public async Task<IslemSonucu<List<FaturaListeSatiri>>> ListeSatirlariAsync(DateTime? baslangic = null, DateTime? bitis = null,
                                                                               int? bayiId = null, bool sadeceVadesiGecen = false)
    {
        if (!Oturum.YetkiVarMi(Yetki.Fatura) && !Oturum.YetkiVarMi(Yetki.CariGoruntule))
            return IslemSonucu<List<FaturaListeSatiri>>.Hata("Bu işlem için yetkiniz yok.");

        DateTime? bas = baslangic?.Date, sonrakiGun = bitis?.Date.AddDays(1);
        DateTime bugun = Simdi.Date;
        var faturalar = await _faturalar.ListeleAsync(x =>
            (bayiId == null || x.BayiId == bayiId) &&
            (bas == null || x.FaturaTarihi >= bas) &&
            (sonrakiGun == null || x.FaturaTarihi < sonrakiGun));
        if (sadeceVadesiGecen) faturalar = faturalar.Where(f => f.VadeTarihi.Date < bugun).ToList();

        var unvanlar = _bayiler is null
            ? new Dictionary<int, string>()
            : (await _bayiler.ListeleAsync()).ToDictionary(b => b.Id, b => b.Unvan);
        var siparisIdleri = faturalar.Select(f => f.SiparisId).ToList();
        var siparisNolari = (await _siparisler.ListeleAsync(s => siparisIdleri.Contains(s.Id))).ToDictionary(s => s.Id, s => s.SiparisNo);

        var liste = faturalar
            .OrderByDescending(f => f.FaturaTarihi).ThenByDescending(f => f.Id)
            .Select(f => new FaturaListeSatiri(f.Id, f.FaturaNo, f.FaturaTarihi, f.VadeTarihi, f.BayiId,
                                               unvanlar.GetValueOrDefault(f.BayiId, $"Bayi {f.BayiId}"),
                                               siparisNolari.GetValueOrDefault(f.SiparisId, ""),
                                               f.AraToplam, f.KdvTutari, f.GenelToplam,
                                               Math.Max(0, (bugun - f.VadeTarihi.Date).Days)))
            .ToList();
        return IslemSonucu<List<FaturaListeSatiri>>.Basari(liste);
    }

    // Fatura çıktısı (yazdır / PDF) için tüm veriyi toplar.
    public async Task<IslemSonucu<FaturaYazdirmaVerisi>> YazdirmaVerisiAsync(int faturaId)
    {
        if (!Oturum.YetkiVarMi(Yetki.Fatura) && !Oturum.YetkiVarMi(Yetki.CariGoruntule))
            return IslemSonucu<FaturaYazdirmaVerisi>.Hata("Bu işlem için yetkiniz yok.");

        var f = await _faturalar.GetirAsync(faturaId);
        if (f is null) return IslemSonucu<FaturaYazdirmaVerisi>.Hata("Fatura bulunamadı.");
        var siparis = await _siparisler.KalemleriyleGetirAsync(f.SiparisId);
        if (siparis is null) return IslemSonucu<FaturaYazdirmaVerisi>.Hata("Faturanın siparişi bulunamadı.");

        var ayar = await _ayarlar.BulAsync(x => true);
        var bayi = siparis.Bayi;
        var kalemler = siparis.Kalemler
            .Select(k => new FaturaKalemSatiri(k.Urun?.UrunKodu ?? "", k.Urun?.Ad ?? $"Ürün {k.UrunId}", k.Urun?.Birim ?? "Adet",
                                               k.Miktar, k.BirimFiyat, k.IskontoOrani, k.KdvOrani, k.IskontoluTutar))
            .ToList();

        return IslemSonucu<FaturaYazdirmaVerisi>.Basari(new FaturaYazdirmaVerisi(
            f.FaturaNo, f.FaturaTarihi, f.VadeTarihi, siparis.SiparisNo,
            ayar?.Unvan ?? "", ayar?.VergiNo, ayar?.VergiDairesi, ayar?.Adres, ayar?.Telefon, ayar?.Logo,
            bayi?.Unvan ?? $"Bayi {f.BayiId}", bayi?.VergiNo ?? "", bayi?.VergiDairesi, bayi?.Adres,
            kalemler, f.AraToplam, f.KdvTutari, f.GenelToplam));
    }

    private static string Ozet(Fatura f) =>
        $"{f.FaturaNo} | Bayi {f.BayiId} | Sipariş {f.SiparisId} | {f.GenelToplam:N2} TL | Vade {f.VadeTarihi:dd.MM.yyyy}";
}
