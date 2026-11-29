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

    public FaturaServisi(ISiparisRepository siparisler, IRepository<Fatura> faturalar,
                         IRepository<CariHareket> cariHareketler, IRepository<FirmaAyar> ayarlar,
                         NumaraServisi numara, IslemLogServisi log, OturumBilgisi oturum, TimeProvider? saat = null)
        : base(oturum, saat)
    {
        _siparisler = siparisler;
        _faturalar = faturalar;
        _cariHareketler = cariHareketler;
        _ayarlar = ayarlar;
        _numara = numara;
        _log = log;
    }

    // Siparişten fatura keser ve cariye borç yazar.
    public async Task<IslemSonucu<Fatura>> KesAsync(int siparisId)
    {
        if (YetkiHatasi(Yetki.Fatura) is string yetkiHatasi) return IslemSonucu<Fatura>.Hata(yetkiHatasi);

        var siparis = await _siparisler.KalemleriyleGetirAsync(siparisId);
        if (siparis is null) return IslemSonucu<Fatura>.Hata("Sipariş bulunamadı.");

        if (siparis.Durum != SiparisDurumu.SevkEdildi && siparis.Durum != SiparisDurumu.TeslimEdildi)
            return IslemSonucu<Fatura>.Hata($"Sadece sevk edilmiş siparişe fatura kesilir. Siparişin durumu: {siparis.Durum}.");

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

    // Fatura listesi. bayiId verilirse sadece o bayinin faturaları.
    public async Task<IslemSonucu<List<Fatura>>> ListeleAsync(int? bayiId = null)
    {
        if (!Oturum.YetkiVarMi(Yetki.Fatura) && !Oturum.YetkiVarMi(Yetki.CariGoruntule))
            return IslemSonucu<List<Fatura>>.Hata("Bu işlem için yetkiniz yok.");

        var liste = await _faturalar.ListeleAsync(x => bayiId == null || x.BayiId == bayiId);
        return IslemSonucu<List<Fatura>>.Basari(liste.OrderByDescending(x => x.FaturaTarihi).ToList());
    }

    private static string Ozet(Fatura f) =>
        $"{f.FaturaNo} | Bayi {f.BayiId} | Sipariş {f.SiparisId} | {f.GenelToplam:N2} TL | Vade {f.VadeTarihi:dd.MM.yyyy}";
}
