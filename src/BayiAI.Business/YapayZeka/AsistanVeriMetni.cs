using System.Globalization;
using System.Text;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;

namespace BayiAI.Business.YapayZeka;

// Sohbetin önceki bir adımı. "Peki borcu ne kadar?" gibi devam soruları anlaşılsın diye yapay zekaya da verilir.
public sealed record SoruCevap(string Soru, string Cevap);

// Serbest soru için satış, bayi, bölge ve kasa özetlerini metne çevirir.
// Tüm toplamları PROGRAM hesaplar; yapay zeka sadece okuyup yorumlar (toplama hatası yapamasın).
// Veritabanına erişmez: Hazır listeleri alır, metin üretir.
public static class AsistanVeriMetni
{
    public const int AySayisi = 12;
    public const int MaksBayi = 40;
    private const int MaksUrun = 20;
    private const int MaksDetayBayi = 3;
    private const int SonSiparisSayisi = 10;

    private static readonly CultureInfo Tr = new("tr-TR");

    // siparisler: Son 12 ayın iptal edilmemiş siparişleri, kalemleriyle.
    // aranan: Önem sırasıyla soru, önceki soru ve önceki cevap; içinde adı geçen ilk bayiler için ayrıntı da eklenir.
    public static void SatisEkle(StringBuilder sb, DateTime bugun, IReadOnlyList<Siparis> siparisler,
                                 IReadOnlyList<Bayi> bayiler, IReadOnlyList<Bolge> bolgeler, IEnumerable<string> aranan,
                                 IReadOnlyDictionary<int, BayiRiskSatiri> riskler)
    {
        DateTime ayBasi = new(bugun.Year, bugun.Month, 1);
        DateTime son30 = bugun.AddDays(-29), onceki30 = bugun.AddDays(-59);   // Bugün dahil son 30 gün ve ondan önceki 30 gün
        var bolgeAdlari = bolgeler.ToDictionary(b => b.Id, b => b.Ad);
        string BolgeAdi(Bayi b) => bolgeAdlari.GetValueOrDefault(b.BolgeId, "bölge yok");
        var bayiSiparisleri = siparisler.ToLookup(s => s.BayiId);
        decimal Ciro(IEnumerable<Siparis> s) => s.Sum(x => x.GenelToplam);

        decimal toplam = Ciro(siparisler);
        sb.AppendLine($"Son {AySayisi} ayın toplam cirosu (KDV dahil sipariş tutarı, iptaller hariç): {TL(toplam)}, {siparisler.Count} sipariş");

        sb.AppendLine($"Son {AySayisi} ayın aylık ciroları:");
        for (var ay = ayBasi.AddMonths(-(AySayisi - 1)); ay <= ayBasi; ay = ay.AddMonths(1))
        {
            var aylik = siparisler.Where(s => s.SiparisTarihi >= ay && s.SiparisTarihi < ay.AddMonths(1)).ToList();
            sb.AppendLine($"- {ay.ToString("MMM yyyy", Tr)}: {TL(Ciro(aylik))}, {aylik.Count} sipariş");
        }

        var sirali = bayiler
            .Select(b => (Bayi: b, Siparisler: bayiSiparisleri[b.Id].ToList()))
            .OrderByDescending(x => Ciro(x.Siparisler)).ThenBy(x => x.Bayi.Unvan)
            .ToList();
        sb.AppendLine($"BAYİ CİROLARI (son {AySayisi} ay, en yüksekten en düşüğe sıralı):");
        int sira = 1;
        foreach (var (b, s) in sirali.Take(MaksBayi))
        {
            sb.Append($"{sira++}. {b.Unvan} | bölge: {BolgeAdi(b)} | ciro: {TL(Ciro(s))}");
            if (toplam > 0) sb.Append($" (payı %{(Ciro(s) * 100 / toplam).ToString("0.#", Tr)})");
            sb.Append($" | {s.Count} sipariş");
            decimal yeni = Ciro(s.Where(x => x.SiparisTarihi >= son30));
            decimal eski = Ciro(s.Where(x => x.SiparisTarihi >= onceki30 && x.SiparisTarihi < son30));
            sb.Append($" | son 30 gün: {TL(yeni)}, önceki 30 gün: {TL(eski)} ({(yeni < eski ? "azaldı" : yeni > eski ? "arttı" : "değişmedi")})");
            sb.Append($" | son sipariş: {(s.Count == 0 ? "yok" : Tarih(s.Max(x => x.SiparisTarihi)))}");
            sb.AppendLine(b.AktifMi ? "" : " | pasif bayi");
        }
        if (sirali.Count > MaksBayi) sb.AppendLine($"... (toplam {sirali.Count} bayi var, cirosu düşük olanlar gösterilmedi)");

        sb.AppendLine($"Bölge ciroları (son {AySayisi} ay):");
        foreach (var g in sirali.GroupBy(x => BolgeAdi(x.Bayi)).OrderByDescending(g => g.Sum(x => Ciro(x.Siparisler))))
            sb.AppendLine($"- {g.Key}: {TL(g.Sum(x => Ciro(x.Siparisler)))}, {g.Count()} bayi");

        sb.AppendLine($"Son {AySayisi} ayda en çok satan ürünler (miktar, KDV hariç tutar):");
        UrunleriEkle(sb, siparisler, MaksUrun);

        var adlar = bayiler.ToDictionary(b => b.Id, b => b.Unvan);
        sb.AppendLine($"Son {SonSiparisSayisi} sipariş:");
        SiparisleriEkle(sb, siparisler, s => $"{adlar.GetValueOrDefault(s.BayiId, "silinmiş bayi")}, ");

        foreach (var b in aranan.SelectMany(m => AdiGecenler(m, bayiler)).DistinctBy(x => x.Id).Take(MaksDetayBayi))
        {
            var s = bayiSiparisleri[b.Id].ToList();
            sb.AppendLine($"BAYİ AYRINTISI: {b.Unvan} ({b.BayiKodu}), bölge: {BolgeAdi(b)}, iskonto: %{b.IskontoOrani.ToString("0.##", Tr)}");
            if (riskler.TryGetValue(b.Id, out var r)) sb.AppendLine($"Bize güncel borcu (bakiye): {TL(r.Bakiye)}, vadesi geçen: {TL(r.VadesiGecen)}");
            if (s.Count == 0) { sb.AppendLine($"- Son {AySayisi} ayda siparişi yok"); continue; }
            sb.AppendLine("Aldığı ürünler:");
            UrunleriEkle(sb, s, MaksUrun);
            sb.AppendLine("Son siparişleri:");
            SiparisleriEkle(sb, s, _ => "", icerik: true);
        }
    }

    // Kasa tarafı: Sadece tahsilat yetkisi olan kullanıcının sorusuna eklenir.
    public static void GelirGiderEkle(StringBuilder sb, DateTime bugun, IReadOnlyList<Tahsilat> tahsilatlar, IReadOnlyList<Masraf> masraflar)
    {
        DateTime ayBasi = new(bugun.Year, bugun.Month, 1);
        sb.AppendLine($"Son {AySayisi} ayın tahsilat ve masrafları (kasa hareketi; kâr değildir, kâr aşağıda ayrıca yazılı):");
        for (var ay = ayBasi.AddMonths(-(AySayisi - 1)); ay <= ayBasi; ay = ay.AddMonths(1))
        {
            decimal gelen = tahsilatlar.Where(t => t.Tarih >= ay && t.Tarih < ay.AddMonths(1)).Sum(t => t.Tutar);
            decimal giden = masraflar.Where(m => m.Tarih >= ay && m.Tarih < ay.AddMonths(1)).Sum(m => m.Tutar);
            sb.AppendLine($"- {ay.ToString("MMM yyyy", Tr)}: tahsilat {TL(gelen)}, masraf {TL(giden)}");
        }
        // Bu ay ve 12 ay ayrı ayrı yazılır; "bu ay en çok neye harcadık?" sorusu yıllık toplamla karışmasın.
        KategorileriEkle(sb, $"Bu ay ({ayBasi.ToString("MMM yyyy", Tr)}) neye harcadık, çoktan aza", masraflar.Where(m => m.Tarih >= ayBasi).ToList());
        KategorileriEkle(sb, $"Son {AySayisi} ayın tamamında neye harcadık, çoktan aza", masraflar);
    }

    private static void KategorileriEkle(StringBuilder sb, string baslik, IReadOnlyCollection<Masraf> masraflar)
    {
        sb.AppendLine($"{baslik} (toplam {TL(masraflar.Sum(m => m.Tutar))}):");
        var gruplar = masraflar.GroupBy(m => m.Kategori).Select(g => (Ad: g.Key, Tutar: g.Sum(m => m.Tutar))).OrderByDescending(x => x.Tutar).ToList();
        if (gruplar.Count == 0) sb.AppendLine("- Yok");
        foreach (var (ad, tutar) in gruplar) sb.AppendLine($"- {ad}: {TL(tutar)}");
    }

    // Kâr rakamları: Sadece kâr görme yetkisi olan kullanıcının sorusuna eklenir.
    public static void KarEkle(StringBuilder sb, DateTime bugun, KarRaporu yil, KarRaporu buAy)
    {
        sb.AppendLine("KÂR (KDV hariç; sevk edilen siparişler; iadeler satıştan düşüldü). Brüt kâr = satış - ürün maliyeti, net kâr = brüt kâr - masraf:");
        void Ozet(string donem, KarRaporu r) => sb.AppendLine(
            $"- {donem}: satış {TL(r.Satis)}, ürün maliyeti {TL(r.Maliyet)}, brüt kâr {TL(r.BrutKar)}, masraf {TL(r.Masraf)}, NET KÂR {TL(r.NetKar)}");
        Ozet($"Bu ay ({bugun.ToString("MMM yyyy", Tr)})", buAy);
        Ozet($"Son {AySayisi} ay toplam", yil);
        if (yil.MaliyetsizSatis > 0)
            sb.AppendLine($"- UYARI: Alış fiyatı girilmemiş ürünlerin {TL(yil.MaliyetsizSatis)} satışı kâra katılmadı. Bu ürünler: {string.Join(", ", yil.MaliyetsizUrunler.Take(10))}. " +
                          "Kâr sorulursa bunu mutlaka söyle.");
        void Liste(string baslik, IEnumerable<KarSatiri> satirlar)
        {
            sb.AppendLine(baslik);
            foreach (var k in satirlar)
                sb.AppendLine($"- {k.Ad}: brüt kâr {TL(k.Kar)}, satış {TL(k.Satis)}, kâr oranı %{k.MarjYuzde?.ToString("0.#", Tr) ?? "0"}");
        }
        Liste($"Aylara göre brüt kâr (son {AySayisi} ay):", yil.Aylar);
        Liste($"En çok kazandıran ürünler (son {AySayisi} ay, çoktan aza):", yil.Urunler.Take(MaksUrun));
        Liste($"En çok kazandıran bayiler (son {AySayisi} ay, çoktan aza):", yil.Bayiler.Take(MaksUrun));
    }

    // Önceki soru ve cevaplar. Uzun cevap kısaltılır; metin gereksiz büyümesin.
    public const int MaksGecmis = 10;
    private const int MaksGecmisCevap = 4000;

    public static void GecmisEkle(StringBuilder sb, IReadOnlyList<SoruCevap> gecmis)
    {
        if (gecmis.Count == 0) return;
        sb.AppendLine("ÖNCEKİ KONUŞMA (devam sorularında buradan devam et; firmanın rakamlarını aşağıdaki güncel verilerden al):");
        foreach (var g in gecmis.TakeLast(MaksGecmis))
        {
            sb.AppendLine($"Kullanıcı: {g.Soru}");
            sb.AppendLine($"Asistan: {(g.Cevap.Length > MaksGecmisCevap ? g.Cevap[..MaksGecmisCevap] + "..." : g.Cevap)}");
        }
        sb.AppendLine();
    }

    // Metinde adı veya kodu geçen bayiler, metindeki sıraya göre. Kullanıcı genelde tam unvanı yazmaz:
    // "Yıldız Gıda Ltd. Şti." için "yıldız" yeter. Kelimenin başına bakılır; "Yıldız'ın", "Yıldıza" gibi ekler de tutar.
    public static List<Bayi> AdiGecenler(string metin, IEnumerable<Bayi> bayiler)
    {
        var kelimeler = Kelimeler(metin);
        int Yer(Bayi b)
        {
            string kod = string.Join(' ', Kelimeler(b.BayiKodu));
            // Aranacak ad: Unvanın ilk kelimesi; "Ak Ticaret" gibi ilk kelime çok kısaysa ilk iki kelime birlikte.
            var ad = Kelimeler(b.Unvan);
            ad = ad.Take(ad.Length > 0 && ad[0].Length < 3 ? 2 : 1).ToArray();
            for (int i = 0; ad.Length > 0 && i + ad.Length <= kelimeler.Length; i++)
                if (kelimeler[i + ad.Length - 1].StartsWith(ad[^1], StringComparison.Ordinal) && (ad.Length == 1 || kelimeler[i] == ad[0]))
                    return i;
            // Kod "B-0004" kelimelere ayrılınca "b 0004" olur; aynı biçimde ara.
            return kod.Length > 0 && $" {string.Join(' ', kelimeler)} ".Contains($" {kod} ") ? 0 : -1;
        }
        return bayiler.Select(b => (Bayi: b, Yer: Yer(b))).Where(x => x.Yer >= 0).OrderBy(x => x.Yer).Select(x => x.Bayi).ToList();
    }

    private static string[] Kelimeler(string metin) =>
        new string(metin.ToLower(Tr).Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static void UrunleriEkle(StringBuilder sb, IEnumerable<Siparis> siparisler, int adet)
    {
        var gruplar = siparisler.SelectMany(s => s.Kalemler).GroupBy(k => k.UrunId)
            .Select(g => (g.First().Urun, Miktar: g.Sum(k => k.Miktar), Tutar: g.Sum(k => k.IskontoluTutar)))
            .OrderByDescending(x => x.Miktar).Take(adet).ToList();
        if (gruplar.Count == 0) sb.AppendLine("- Yok");
        foreach (var (urun, miktar, tutar) in gruplar)
            sb.AppendLine($"- {urun?.UrunKodu} {urun?.Ad}: {miktar} {urun?.Birim}, {TL(tutar)}");
    }

    private static void SiparisleriEkle(StringBuilder sb, IReadOnlyCollection<Siparis> siparisler, Func<Siparis, string> bayi, bool icerik = false)
    {
        if (siparisler.Count == 0) sb.AppendLine("- Yok");
        foreach (var s in siparisler.OrderByDescending(x => x.SiparisTarihi).Take(SonSiparisSayisi))
        {
            string urunler = icerik ? $", ürünler: {string.Join("; ", s.Kalemler.Select(k => $"{k.Miktar} {k.Urun?.Birim} {k.Urun?.Ad}"))}" : "";
            sb.AppendLine($"- {s.SiparisNo}: {Tarih(s.SiparisTarihi)}, {bayi(s)}{TL(s.GenelToplam)}, durum: {s.Durum.Adi()}{urunler}");
        }
    }

    private static string Tarih(DateTime t) => t.ToString("d MMM yyyy", Tr);
    private static string TL(decimal tutar) => tutar.ToString("N2", Tr) + " TL";
}
