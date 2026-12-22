using System.Globalization;
using System.Text;
using BayiAI.Business.Guvenlik;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Exceptions;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.Servisler;

// Toplu yüklemenin sonucu: Kaç kayıt eklendi, hangi satırlar neden eklenemedi.
public record TopluYuklemeSonucu(int Eklenen, int Atlanan, List<string> Hatalar);

// Excel'den toplu bayi ve ürün yükleme.
// Bu sınıf Excel dosyasını bilmez: Ekran dosyayı okur, satırları "başlık → değer" sözlükleri olarak verir.
// Böylece iş kuralları Excel olmadan da test edilebilir.
// Her satır normal kayıt servisinden (BayiServisi / UrunServisi) geçer: Vergi no kontrolü, aynı kod kontrolü,
// otomatik bayi kodu, işlem logu... hepsi tek tek girilen kayıtla aynı. Hatalı satır atlanır, diğerleri eklenir.
public class TopluYuklemeServisi : ServisBase
{
    // Şablon dosyasındaki başlıklar (ekran şablonu bu sırayla oluşturur).
    public static readonly string[] BayiBasliklari =
        { "Unvan", "Vergi No", "Vergi Dairesi", "Yetkili", "Telefon", "E-posta", "Bölge", "İskonto %", "Risk Limiti", "Adres" };

    public static readonly string[] UrunBasliklari =
        { "Kod", "Ad", "Kategori", "Birim", "Liste Fiyatı", "Alış Fiyatı", "KDV %", "Kritik Stok", "Başlangıç Stoğu" };

    private readonly BayiServisi _bayiServisi;
    private readonly UrunServisi _urunServisi;
    private readonly IRepository<Bolge> _bolgeler;
    private readonly IRepository<Kategori> _kategoriler;

    public TopluYuklemeServisi(BayiServisi bayiServisi, UrunServisi urunServisi,
                               IRepository<Bolge> bolgeler, IRepository<Kategori> kategoriler,
                               OturumBilgisi oturum, TimeProvider? saat = null)
        : base(oturum, saat)
    {
        _bayiServisi = bayiServisi;
        _urunServisi = urunServisi;
        _bolgeler = bolgeler;
        _kategoriler = kategoriler;
    }

    // satirlar: Excel'in 2. satırından itibaren her satır. Anahtar: Başlık (büyük/küçük harf, boşluk, Türkçe karakter fark etmez).
    public async Task<IslemSonucu<TopluYuklemeSonucu>> BayileriYukleAsync(List<Dictionary<string, string>> satirlar)
    {
        if (YetkiHatasi(Yetki.BayiDuzenle) is string hata) return IslemSonucu<TopluYuklemeSonucu>.Hata(hata);
        if (satirlar.Count == 0) return IslemSonucu<TopluYuklemeSonucu>.Hata("Dosyada yüklenecek satır yok.");

        // Bölge adı → Id (adı sadeleştirerek: "Güneydoğu Anadolu" = "guneydoguanadolu").
        var bolgeler = (await _bolgeler.ListeleAsync()).ToDictionary(b => Sadelestir(b.Ad), b => b.Id);

        int eklenen = 0, atlanan = 0;
        var hatalar = new List<string>();
        for (int i = 0; i < satirlar.Count; i++)
        {
            int satirNo = i + 2;   // 1. satır başlık
            var s = Sadelestir(satirlar[i]);
            if (s.Values.All(string.IsNullOrWhiteSpace)) { atlanan++; continue; }   // Boş satır

            try
            {
                string bolgeAdi = Al(s, "bolge");
                if (!bolgeler.TryGetValue(Sadelestir(bolgeAdi), out int bolgeId))
                    throw new IsKuraliException(bolgeAdi.Length == 0 ? "Bölge boş." : $"'{bolgeAdi}' adında bölge yok.");

                var bayi = new Bayi
                {
                    Unvan = Al(s, "unvan"),
                    VergiNo = Al(s, "vergino"),
                    VergiDairesi = BosIseNull(Al(s, "vergidairesi")),
                    YetkiliAdSoyad = BosIseNull(Al(s, "yetkili")),
                    Telefon = BosIseNull(Al(s, "telefon")),
                    Eposta = BosIseNull(Al(s, "eposta")),
                    Adres = BosIseNull(Al(s, "adres")),
                    BolgeId = bolgeId,
                    IskontoOrani = Sayi(s, "iskonto", "İskonto"),     // 0-50 dışıysa IsKuraliException
                    RiskLimiti = Sayi(s, "risklimiti", "Risk limiti")
                };

                var sonuc = await _bayiServisi.KaydetAsync(bayi);
                if (sonuc.Basarili) eklenen++;
                else hatalar.Add($"Satır {satirNo}: {sonuc.Mesaj.Replace(Environment.NewLine, " ")}");
            }
            catch (IsKuraliException ex)
            {
                hatalar.Add($"Satır {satirNo}: {ex.Message}");
            }
        }
        return IslemSonucu<TopluYuklemeSonucu>.Basari(new TopluYuklemeSonucu(eklenen, atlanan, hatalar),
            $"{eklenen} bayi eklendi, {hatalar.Count} satır eklenemedi.");
    }

    public async Task<IslemSonucu<TopluYuklemeSonucu>> UrunleriYukleAsync(List<Dictionary<string, string>> satirlar)
    {
        if (YetkiHatasi(Yetki.UrunDuzenle) is string hata) return IslemSonucu<TopluYuklemeSonucu>.Hata(hata);
        // Dosyada alış fiyatları var; onları sadece yönetici görür ve girer.
        if (YetkiHatasi(Yetki.KarGoruntule) is string maliyetHatasi) return IslemSonucu<TopluYuklemeSonucu>.Hata(maliyetHatasi);
        if (satirlar.Count == 0) return IslemSonucu<TopluYuklemeSonucu>.Hata("Dosyada yüklenecek satır yok.");

        // Kategori adı → Id. Aynı adda iki kategori varsa (farklı üst kategoride) ilki alınır.
        var kategoriler = (await _kategoriler.ListeleAsync())
            .GroupBy(k => Sadelestir(k.Ad)).ToDictionary(g => g.Key, g => g.First().Id);

        int eklenen = 0, atlanan = 0;
        var hatalar = new List<string>();
        for (int i = 0; i < satirlar.Count; i++)
        {
            int satirNo = i + 2;
            var s = Sadelestir(satirlar[i]);
            if (s.Values.All(string.IsNullOrWhiteSpace)) { atlanan++; continue; }

            try
            {
                string kategoriAdi = Al(s, "kategori");
                if (!kategoriler.TryGetValue(Sadelestir(kategoriAdi), out int kategoriId))
                    throw new IsKuraliException(kategoriAdi.Length == 0 ? "Kategori boş." : $"'{kategoriAdi}' adında kategori yok.");

                string birim = Al(s, "birim");
                var urun = new Urun
                {
                    UrunKodu = Al(s, "kod"),
                    Ad = Al(s, "ad"),
                    KategoriId = kategoriId,
                    Birim = birim.Length == 0 ? "Adet" : birim,
                    ListeFiyati = Sayi(s, "listefiyati", "Liste fiyatı"),
                    KdvOrani = Al(s, "kdv").Length == 0 ? 20 : Sayi(s, "kdv", "KDV"),
                    KritikStok = (int)Sayi(s, "kritikstok", "Kritik stok")
                };
                int baslangicStogu = (int)Sayi(s, "baslangicstogu", "Başlangıç stoğu");

                decimal alisFiyati = Sayi(s, "alisfiyati", "Alış fiyatı");   // Boşsa 0 olur, ürün servisi reddeder

                var sonuc = await _urunServisi.KaydetAsync(urun, alisFiyati);
                if (!sonuc.Basarili)
                {
                    hatalar.Add($"Satır {satirNo}: {sonuc.Mesaj.Replace(Environment.NewLine, " ")}");
                    continue;
                }
                eklenen++;

                // Başlangıç stoğu varsa stok girişi olarak yazılır (stok hareketi de oluşur).
                if (baslangicStogu > 0)
                {
                    var stok = await _urunServisi.StokGirisAsync(sonuc.Veri!.Id, baslangicStogu, "Excel'den ilk stok", alisFiyati > 0 ? alisFiyati : null);
                    if (!stok.Basarili) hatalar.Add($"Satır {satirNo}: Ürün eklendi ama stok girilemedi ({stok.Mesaj}).");
                }
            }
            catch (IsKuraliException ex)
            {
                hatalar.Add($"Satır {satirNo}: {ex.Message}");
            }
        }
        return IslemSonucu<TopluYuklemeSonucu>.Basari(new TopluYuklemeSonucu(eklenen, atlanan, hatalar),
            $"{eklenen} ürün eklendi, {hatalar.Count} satır eklenemedi.");
    }

    // ---------------- Yardımcılar ----------------

    private static string Al(Dictionary<string, string> s, string anahtar) =>
        s.TryGetValue(anahtar, out var deger) ? (deger ?? "").Trim() : "";

    private static string? BosIseNull(string deger) => deger.Length == 0 ? null : deger;

    // Sayı okuma: Boşsa 0. "1.250,50" (Türkçe) ve "1250.50" (Excel'in ham değeri) ikisi de olur.
    private static decimal Sayi(Dictionary<string, string> s, string anahtar, string ad)
    {
        string metin = Al(s, anahtar).Replace("%", "").Replace("TL", "").Trim();
        if (metin.Length == 0) return 0;

        // Hangi biçimde yazılmış? Virgül varsa Türkçe ("1.250,50"). Virgül yoksa ve tek nokta varsa:
        // noktadan sonra tam 3 rakam → binlik ayırıcı ("1.250" = 1250), değilse ondalık ("45.5" = 45,5).
        var kultur = new CultureInfo("tr-TR");
        int nokta = metin.Count(c => c == '.');
        if (!metin.Contains(',') && nokta == 1 && metin.Length - metin.IndexOf('.') - 1 != 3)
            kultur = CultureInfo.InvariantCulture;

        if (decimal.TryParse(metin, NumberStyles.Number, kultur, out var sayi)) return sayi;
        throw new IsKuraliException($"{ad} sayı olmalı ('{metin}').");
    }

    // Başlıkları sadeleştirir: "İskonto %" → "iskonto", "E-posta" → "eposta".
    private static Dictionary<string, string> Sadelestir(Dictionary<string, string> satir)
    {
        var sonuc = new Dictionary<string, string>();
        foreach (var (baslik, deger) in satir) sonuc[Sadelestir(baslik)] = deger;
        return sonuc;
    }

    // Türkçe karakterleri İngilizce karşılığına çevirir, harf ve rakam dışını atar, küçük harf yapar.
    public static string Sadelestir(string metin)
    {
        var sb = new StringBuilder();
        foreach (char c in metin.Trim())
        {
            char k = c switch
            {
                'ı' or 'I' or 'İ' or 'i' => 'i',
                'ş' or 'Ş' => 's',
                'ğ' or 'Ğ' => 'g',
                'ü' or 'Ü' => 'u',
                'ö' or 'Ö' => 'o',
                'ç' or 'Ç' => 'c',
                _ => char.ToLowerInvariant(c)
            };
            if (char.IsLetterOrDigit(k)) sb.Append(k);
        }
        return sb.ToString();
    }
}
