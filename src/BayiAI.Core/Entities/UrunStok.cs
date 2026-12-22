using BayiAI.Core.Enums;
using BayiAI.Core.Exceptions;

namespace BayiAI.Core.Entities;

public class Urun : BaseEntity
{
    public string UrunKodu { get; set; } = "";
    public string Ad { get; set; } = "";
    public string Birim { get; set; } = "Adet";
    public decimal ListeFiyati { get; set; }
    public decimal KdvOrani { get; set; } = 20;
    public int KritikStok { get; set; }
    public bool AktifMi { get; set; } = true;

    public int KategoriId { get; set; }
    public Kategori? Kategori { get; set; }

    /// <summary>Stok yalnızca StokGir / StokDus metotlarıyla değişir.</summary>
    public int StokMiktari { get; private set; }

    /// <summary>
    /// Ağırlıklı ortalama alış fiyatı (KDV hariç, birim başına). 0: henüz girilmedi, maliyet bilinmiyor.
    /// Yalnızca StokGir (fiyatlı giriş) ve AlisFiyatiBelirle (elle düzeltme) ile değişir.
    /// </summary>
    public decimal AlisFiyati { get; private set; }

    public bool KritikSeviyedeMi => StokMiktari <= KritikStok;

    /// <param name="alisFiyati">Gelen malın birim alış fiyatı. Verilirse ortalama yeniden hesaplanır; null ise ortalama değişmez.</param>
    public void StokGir(int miktar, decimal? alisFiyati = null)
    {
        if (miktar <= 0) throw new IsKuraliException("Giriş miktarı sıfırdan büyük olmalı.");
        if (alisFiyati is <= 0) throw new IsKuraliException("Alış fiyatı sıfırdan büyük olmalı.");

        // Ağırlıklı ortalama: Depoda 100 adet 10 TL'lik mal varken 50 adet 16 TL'den gelirse
        // (100×10 + 50×16) / 150 = 12 TL. Eski ortalama bilinmiyorsa (0) yeni fiyat doğrudan ortalama olur.
        if (alisFiyati is decimal yeni)
            AlisFiyati = AlisFiyati == 0 ? yeni
                : Math.Round((StokMiktari * AlisFiyati + miktar * yeni) / (StokMiktari + miktar), 4);
        StokMiktari += miktar;
    }

    /// <summary>Ortalama alış fiyatını elle belirler (ürün kartı).</summary>
    public void AlisFiyatiBelirle(decimal fiyat)
    {
        if (fiyat < 0) throw new IsKuraliException("Alış fiyatı negatif olamaz.");
        AlisFiyati = fiyat;
    }

    public void StokDus(int miktar)
    {
        if (miktar <= 0) throw new IsKuraliException("Çıkış miktarı sıfırdan büyük olmalı.");
        if (miktar > StokMiktari) throw new YetersizStokException(Ad, StokMiktari, miktar);
        StokMiktari -= miktar;
    }
}

public class StokHareket : BaseEntity
{
    public int UrunId { get; set; }
    public Urun? Urun { get; set; }
    public DateTime Tarih { get; set; } = DateTime.Now;
    public StokHareketTipi HareketTipi { get; set; }
    public int Miktar { get; set; }
    public decimal? BirimMaliyet { get; set; }   // Girişte: alış fiyatı. Çıkışta: malın o andaki maliyeti. Bilinmiyorsa boş.
    public string? Aciklama { get; set; }
    public string? TeslimEden { get; set; }      // Girişte: Malı depoya getiren kişi / firma. Çıkışta bu bilgi Sevkiyat'tadır.
    public int? SevkiyatId { get; set; }
    public Sevkiyat? Sevkiyat { get; set; }
    public int KullaniciId { get; set; }
}
