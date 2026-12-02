using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Localization;

namespace BayiAI.UI.Altyapi;

// UYGULAMANIN TASARIM SİSTEMİ: Tüm renkler, yazı boyutları ve boşluklar burada tanımlanır.
// Ekranlar renkleri ve yazı tiplerini doğrudan yazmaz, buradan alır. Böylece tüm program tek yerden değişir.
// (WPF'teki Colors.xaml / Styles.xaml dosyalarının WinForms karşılığı.)
public static class Tema
{
    // ---------- RENKLER ----------
    // Hex kodlarından renk üretir: Renk("#2563EB")
    private static Color Renk(string hex) => ColorTranslator.FromHtml(hex);

    // Sol menü (koyu)
    public static readonly Color MenuZemin = Renk("#1E2430");
    public static readonly Color MenuUzerinde = Renk("#283142");   // Fare üzerindeyken
    public static readonly Color MenuYazi = Renk("#E2E8F0");
    public static readonly Color MenuGrupYazi = Renk("#94A3B8");

    // Çalışma alanı ve kartlar
    public static readonly Color Zemin = Renk("#F1F5F9");          // Göz yormayan buz grisi
    public static readonly Color Kart = Color.White;
    public static readonly Color Kenarlik = Renk("#E2E8F0");
    public static readonly Color TabloBaslik = Renk("#F8FAFC");    // Tablo başlık satırı
    public static readonly Color TabloCiftSatir = Renk("#F8FAFC"); // Okumayı kolaylaştıran çizgili satırlar
    public static readonly Color TabloSecili = Renk("#DBEAFE");    // Seçili satır (açık mavi)

    // Yazı renkleri (koyudan açığa)
    public static readonly Color SayfaBasligiYazi = Renk("#0F172A");
    public static readonly Color KartBasligiYazi = Renk("#1E293B");
    public static readonly Color GovdeYazi = Renk("#334155");
    public static readonly Color YardimciYazi = Renk("#64748B");

    // Vurgu (birincil düğmeler, seçili menü, bağlantılar)
    public static readonly Color Vurgu = Renk("#2563EB");
    public static readonly Color VurguKoyu = Renk("#1D4ED8");

    // Anlam renkleri (KPI kartları, rozetler, uyarılar)
    public static readonly Color Mavi = Renk("#2563EB");      // Ciro / genel özet
    public static readonly Color Turuncu = Renk("#EA580C");   // Masraf / borç / uyarı
    public static readonly Color Turkuaz = Renk("#0D9488");   // Stok değeri / yapay zeka
    public static readonly Color Yesil = Renk("#16A34A");     // Tahsilat / onaylı
    public static readonly Color Kirmizi = Renk("#DC2626");   // Vadesi geçen / riskli / sil

    // Rozetlerin açık zeminleri (yazı rengi yukarıdaki koyu tonlar)
    public static readonly Color MaviAcik = Renk("#DBEAFE");
    public static readonly Color TuruncuAcik = Renk("#FFEDD5");
    public static readonly Color TurkuazAcik = Renk("#CCFBF1");
    public static readonly Color YesilAcik = Renk("#DCFCE7");
    public static readonly Color KirmiziAcik = Renk("#FEE2E2");
    public static readonly Color GriAcik = Renk("#E2E8F0");

    // ---------- YAZI TİPLERİ ----------
    // Boyutlar "punto" (pt) cinsindendir: 10,5 pt ≈ 14 piksel (%100 ölçekte).
    public const string YaziAilesi = "Segoe UI";
    public const string KalinYaziAilesi = "Segoe UI Semibold";   // Yarı kalın: başlıklar için

    public const float SayfaBasligiBoyut = 16F;   // ≈ 21 px
    public const float KartBasligiBoyut = 12F;    // ≈ 16 px
    public const float GovdeBoyut = 10.5F;        // ≈ 14 px
    public const float YardimciBoyut = 9F;        // ≈ 12 px

    public static Font Yazi(float boyut = GovdeBoyut) => new(YaziAilesi, boyut);
    public static Font KalinYazi(float boyut = GovdeBoyut) => new(KalinYaziAilesi, boyut);

    // ---------- ÖLÇÜLER (%100 ekrana göre; Olcekleme sınıfı gerçek ölçeğe büyütür) ----------
    public const int DugmeMinYukseklik = 36;
    public static readonly Padding DugmeIcBosluk = new(14, 6, 14, 6);
    public const int KartIcBosluk = 16;
    public const int KartDisBosluk = 8;
    public const int TabloSatirYuksekligi = 34;

    // ---------- UYGULAMA ----------
    // Program başlarken bir kez çağrılır (Program.cs). Tüm DevExpress kontrollerinin varsayılanlarını ayarlar.
    public static void Uygula()
    {
        // Sade, düz DevExpress teması ("Basic") ve bizim vurgu rengimiz.
        UserLookAndFeel.Default.SetSkinStyle("Basic");
        WindowsFormsSettings.SetAccentColor(Vurgu);

        // Tüm kontrollerin varsayılan yazısı: Segoe UI (Türkçe karakterler net görünür). Eskiden Tahoma 8,25'ti.
        WindowsFormsSettings.DefaultFont = Yazi(10F);
        WindowsFormsSettings.DefaultMenuFont = Yazi(10F);

        // Tablolardaki İngilizce yazılar ("Enter text to search...", "Find") Türkçe olsun.
        GridLocalizer.Active = new TurkceTabloYazilari();
    }

    // Tablonun arama kutusundaki İngilizce metinlerin Türkçeleri. Listede olmayanlar DevExpress'in kendi metniyle kalır.
    private sealed class TurkceTabloYazilari : GridLocalizer
    {
        public override string GetLocalizedString(GridStringId id) => id switch
        {
            GridStringId.FindNullPrompt => "Aramak için yazın...",
            GridStringId.FindControlFindButton => "Ara",
            GridStringId.FindControlClearButton => "Temizle",
            GridStringId.FindControlNextButton => "Sonraki",
            GridStringId.FindControlPrevButton => "Önceki",
            _ => base.GetLocalizedString(id)
        };
    }
}
