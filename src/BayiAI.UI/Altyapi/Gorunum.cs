using System.Drawing.Drawing2D;
using DevExpress.Data;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;

namespace BayiAI.UI.Altyapi;

// Düğmenin görevine göre görünümü:
//   Birincil: Ekranın asıl işi (Kaydet, Gönder, Yeni sipariş) → dolu mavi.
//   Ikincil:  Yardımcı işler (Temizle, Kopyala, Excel'e aktar) → beyaz, çerçeveli.
//   Tehlike:  Geri alınamayan/riskli işler (Sil, İptal et, Çıkış Yap) → kırmızı yazılı.
public enum DugmeTuru { Ikincil, Birincil, Tehlike }

// Kodla kurulan ekranların ortak görsel parçaları: buton, etiket, değer kutusu, kart, tablo, sütun, rozet.
// Renk ve yazı ölçüleri Tema sınıfından gelir; böylece tüm ekranlar aynı tasarım dilini konuşur.
// KIRPILMA KURALI: Düğme ve başlıklar sabit boyutlu değil, yazıya göre büyür (AutoSize + en küçük boyut).
public static class Gorunum
{
    // Eski adlar: Ekranlar bunları kullanmaya devam edebilsin diye Tema'ya yönlendirildi.
    public static readonly Color SonukYazi = Tema.YardimciYazi;
    public static readonly Color Vurgu = Tema.Vurgu;
    public static readonly Color Kirmizi = Tema.Kirmizi;
    public static readonly Color Yesil = Tema.Yesil;

    // Yazı tipi. Kalın (Bold) istenirse "Segoe UI Semibold" kullanılır: daha yumuşak ve okunaklı.
    public static Font Yazi(float boyut = 10F, FontStyle stil = FontStyle.Regular) =>
        stil.HasFlag(FontStyle.Bold)
            ? new Font(Tema.KalinYaziAilesi, boyut, stil & ~FontStyle.Bold)
            : new Font(Tema.YaziAilesi, boyut, stil);

    // Düğmenin yazısından varsayılan türünü bulur. Tek bir kural seti: Tüm ekranlarda aynı iş aynı renkte görünür.
    //   Birincil: Kaydet, Yeni..., Ekle, Onayla, Sevk et, Listele, Getir, Giriş, Gönder, Tahsilat al, Dosya seç ve yükle
    //   Tehlike:  Sil, İptal et, Kaldır, Sıfırla, Seçiliyi çıkar, Çıkış Yap
    //   Diğerleri (Vazgeç, Excel'e aktar, Yenile, Temizle...): İkincil
    public static DugmeTuru TurTahmini(string? metin)
    {
        string m = (metin ?? "").Trim().ToLower(new System.Globalization.CultureInfo("tr-TR"));
        string[] tehlike = { "sil", "seçiliyi sil", "iptal et", "kaldır", "sıfırla", "şifre sıfırla", "seçiliyi çıkar", "çıkış yap" };
        if (tehlike.Contains(m)) return DugmeTuru.Tehlike;
        string[] birincilBaslangic = { "kaydet", "siparişi kaydet", "yeni", "ekle", "onayla", "sevk et", "listele", "getir", "ekstre getir",
                                       "giriş", "gönder", "tahsilat al", "dosya seç", "risk yorumu", "satış tahmini" };
        if (birincilBaslangic.Any(b => m == b || m.StartsWith(b + " "))) return DugmeTuru.Birincil;
        return DugmeTuru.Ikincil;
    }

    // Düğme. genislik: En küçük genişlik; yazı uzunsa düğme kendiliğinden genişler, asla kesilmez.
    // tur: Verilmezse yazısına göre seçilir (TurTahmini).
    public static SimpleButton Buton(string metin, EventHandler tikla, int genislik = 130, DugmeTuru? tur = null)
    {
        var secilenTur = tur ?? TurTahmini(metin);
        var b = new SimpleButton
        {
            Text = metin,
            AutoSize = true,
            MinimumSize = new Size(genislik, Tema.DugmeMinYukseklik),
            Size = new Size(genislik, Tema.DugmeMinYukseklik),
            Padding = Tema.DugmeIcBosluk,
            Margin = new Padding(0, 8, 8, 0),
            Cursor = Cursors.Hand
        };
        b.Appearance.Font = secilenTur == DugmeTuru.Birincil ? Tema.KalinYazi(10F) : Yazi(10F);
        b.Appearance.Options.UseFont = true;
        DugmeRengi(b, secilenTur);
        b.Click += tikla;
        return b;
    }

    // Var olan bir düğmenin türünü değiştirir (ör. Designer'da çizilmiş "Kaydet" düğmesini birincil yapmak için).
    public static void DugmeRengi(SimpleButton b, DugmeTuru tur)
    {
        (Color zemin, Color yazi, Color uzerinde) = tur switch
        {
            DugmeTuru.Birincil => (Tema.Vurgu, Color.White, Tema.VurguKoyu),
            DugmeTuru.Tehlike => (Color.White, Tema.Kirmizi, Tema.KirmiziAcik),
            _ => (Color.White, Tema.GovdeYazi, Tema.Zemin)
        };
        b.Appearance.BackColor = zemin;
        b.Appearance.ForeColor = yazi;
        b.Appearance.Options.UseBackColor = true;
        b.Appearance.Options.UseForeColor = true;
        b.AppearanceHovered.BackColor = uzerinde;
        b.AppearanceHovered.ForeColor = yazi;
        b.AppearanceHovered.Options.UseBackColor = true;
        b.AppearanceHovered.Options.UseForeColor = true;
    }

    public static LabelControl Etiket(string metin, float boyut = 10F, FontStyle stil = FontStyle.Regular, Color? renk = null)
    {
        var lbl = new LabelControl { Text = metin, AutoSizeMode = LabelAutoSizeMode.None, Dock = DockStyle.Fill, AutoEllipsis = true };
        lbl.Appearance.Font = Yazi(boyut, stil);
        lbl.Appearance.Options.UseFont = true;
        lbl.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        lbl.Appearance.Options.UseTextOptions = true;
        lbl.Appearance.ForeColor = renk ?? Tema.GovdeYazi;
        lbl.Appearance.Options.UseForeColor = true;
        return lbl;
    }

    // Ekranın sol üstündeki sayfa başlığı. Genişliği VE yüksekliği yazıya göre (Türkçe harflerin alt/üst uçları kesilmez).
    public static LabelControl Baslik(string metin)
    {
        var lbl = Etiket(metin, Tema.SayfaBasligiBoyut, FontStyle.Bold, Tema.SayfaBasligiYazi);
        lbl.AutoSizeMode = LabelAutoSizeMode.Default;
        lbl.AutoEllipsis = false;
        lbl.Dock = DockStyle.None;
        lbl.Margin = new Padding(6, 10, 24, 6);
        return lbl;
    }

    // Dar ekranda sığmayan üst çubuk düğmeleri kesilmesin: Çubuk alt satıra geçer, bulunduğu satır o kadar yükselir.
    // Sadece tek sütunlu yerleşimin sabit yükseklikli satırındaki, soldan sağa dizilen çubuklara uygulanır.
    public static void CubuklariSarmala(Control kok)
    {
        foreach (Control c in kok.Controls) CubuklariSarmala(c);

        if (kok is not FlowLayoutPanel { Dock: DockStyle.Fill, WrapContents: false, FlowDirection: FlowDirection.LeftToRight } cubuk) return;
        if (cubuk.Parent is not TableLayoutPanel { ColumnCount: 1 } tablo) return;
        int sira = tablo.GetRow(cubuk);
        if (sira < 0 || sira >= tablo.RowStyles.Count || tablo.RowStyles[sira].SizeType != SizeType.Absolute) return;

        var satir = tablo.RowStyles[sira];
        float enAz = satir.Height;
        cubuk.WrapContents = true;
        bool bekliyor = false;
        void Ayarla()
        {
            bekliyor = false;
            if (cubuk.IsDisposed || cubuk.Width <= 0) return;
            var gorunenler = cubuk.Controls.Cast<Control>().Where(c => c.Visible).ToList();
            if (gorunenler.Count == 0) return;
            float gereken = Math.Max(enAz, gorunenler.Max(c => c.Bottom + c.Margin.Bottom) + cubuk.Padding.Bottom);
            if (Math.Abs(satir.Height - gereken) > 1) satir.Height = gereken;
        }
        // Pencere boyutu veya düğmelerin görünürlüğü değişince. BeginInvoke: Önce düğmeler yerine otursun, sonra ölçülsün.
        cubuk.Layout += (_, _) =>
        {
            if (bekliyor || !cubuk.IsHandleCreated) return;
            bekliyor = true;
            cubuk.BeginInvoke(Ayarla);
        };
        cubuk.PerformLayout();
    }

    // Filtre çubuğundaki küçük etiket ("Başlangıç", "Bitiş"...).
    public static LabelControl FiltreEtiketi(string metin)
    {
        var lbl = Etiket(metin, 10F, FontStyle.Regular, Tema.YardimciYazi);
        lbl.AutoSizeMode = LabelAutoSizeMode.Default;
        lbl.AutoEllipsis = false;
        lbl.Dock = DockStyle.None;
        lbl.Margin = new Padding(0, 17, 6, 0);
        return lbl;
    }

    // Üst çubuktaki tarih kutusu.
    public static DateEdit TarihKutusu(DateTime deger)
    {
        var d = new DateEdit { Width = 140, Margin = new Padding(0, 12, 12, 0), EditValue = deger };
        d.Properties.Appearance.Font = Yazi(10F);
        d.Properties.Appearance.Options.UseFont = true;
        return d;
    }

    // Özet (KPI) kartı: Üstte küçük başlık, altında büyük değer. deger: Sonradan doldurulacak etiket dışarı verilir.
    // vurgu: Verilirse kartın solunda o renkte ince bir şerit olur (ör. Tema.Turuncu: uyarı/borç).
    public static Control Kutu(string baslik, out LabelControl deger, Color? vurgu = null)
    {
        var panel = KartPaneli();
        panel.Margin = new Padding(Tema.KartDisBosluk / 2 + 2);
        // Zemin açıkça beyaz: "Transparent" bırakılınca DevExpress paneli altta gri görünüyordu.
        var ic = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, Padding = new Padding(14, 8, 12, 8), BackColor = Tema.Kart };
        ic.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        ic.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        deger = Etiket("-", KutuDegerBoyut, FontStyle.Bold, Tema.SayfaBasligiYazi);
        var etiket = deger;   // out parametresi olay içinde kullanılamadığı için kopyası
        etiket.TextChanged += (_, _) => KutuyaSigdir(etiket);
        etiket.SizeChanged += (_, _) => KutuyaSigdir(etiket);
        ic.Controls.Add(Etiket(baslik, 10F, FontStyle.Bold, Tema.YardimciYazi), 0, 0);
        ic.Controls.Add(deger, 0, 1);
        panel.Controls.Add(ic);
        if (vurgu is Color renk)
            panel.Controls.Add(new Panel { Dock = DockStyle.Left, Width = 5, BackColor = renk });
        return panel;
    }

    // Özet kutusundaki değerin normal ve en küçük yazı boyutu.
    private const float KutuDegerBoyut = 20F;
    private const float KutuDegerEnKucuk = 11F;

    // Değer kutuya sığmıyorsa (ör. dar ekranda uzun tutar) yazıyı sığana kadar küçültür; yer açılınca tekrar büyütür.
    private static void KutuyaSigdir(LabelControl etiket)
    {
        if (etiket.IsDisposed || etiket.Width <= 0 || string.IsNullOrEmpty(etiket.Text)) return;

        using var g = etiket.CreateGraphics();
        float boyut = KutuDegerBoyut;
        while (boyut > KutuDegerEnKucuk)
        {
            using var deneme = Yazi(boyut, FontStyle.Bold);
            if (TextRenderer.MeasureText(g, etiket.Text, deneme).Width <= etiket.Width) break;
            boyut -= 1F;
        }
        if (Math.Abs(etiket.Appearance.Font.Size - boyut) > 0.1F)
            etiket.Appearance.Font = Yazi(boyut, FontStyle.Bold);
    }

    // Eşit genişlikte kutu satırı.
    public static TableLayoutPanel KutuSatiri(params Control[] kutular)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = kutular.Length, Margin = Padding.Empty };
        for (int i = 0; i < kutular.Length; i++)
        {
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / kutular.Length));
            t.Controls.Add(kutular[i], i, 0);
        }
        return t;
    }

    // Beyaz, ince çerçeveli kart zemini.
    public static PanelControl KartPaneli()
    {
        var panel = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.Simple };
        panel.Appearance.BackColor = Tema.Kart;
        panel.Appearance.BorderColor = Tema.Kenarlik;
        panel.Appearance.Options.UseBackColor = true;
        panel.Appearance.Options.UseBorderColor = true;
        return panel;
    }

    // Başlıklı kart (ör. "Sipariş listesi", "Cevap"). Beyaz zemin, ince çerçeve, yarı kalın başlık.
    public static GroupControl Grup(string baslik, Control icerik)
    {
        var grup = new GroupControl { Text = baslik, Dock = DockStyle.Fill, Margin = new Padding(Tema.KartDisBosluk / 2 + 2), GroupStyle = GroupStyle.Card };
        grup.AppearanceCaption.Font = Tema.KalinYazi(Tema.KartBasligiBoyut);
        grup.AppearanceCaption.ForeColor = Tema.KartBasligiYazi;
        grup.AppearanceCaption.Options.UseFont = true;
        grup.AppearanceCaption.Options.UseForeColor = true;
        grup.Appearance.BackColor = Tema.Kart;
        grup.Appearance.BorderColor = Tema.Kenarlik;
        grup.Appearance.Options.UseBackColor = true;
        grup.Appearance.Options.UseBorderColor = true;
        icerik.Dock = DockStyle.Fill;
        grup.Controls.Add(icerik);
        return grup;
    }

    // Salt okunur, sade tablo. altToplam: Alt satırda toplamlar görünsün mü.
    public static (GridControl Grid, GridView Gorunum) Tablo(bool altToplam = false, bool aramaKutusu = false)
    {
        var grid = new GridControl { Dock = DockStyle.Fill };
        var gv = new GridView(grid);
        grid.MainView = gv;
        grid.ViewCollection.Add(gv);
        TabloStili(gv);
        gv.OptionsBehavior.Editable = false;
        gv.OptionsView.ShowGroupPanel = false;
        gv.OptionsView.ShowIndicator = false;
        gv.OptionsView.ColumnAutoWidth = true;
        gv.OptionsView.ShowFooter = altToplam;
        gv.OptionsFind.AlwaysVisible = aramaKutusu;
        return (grid, gv);
    }

    // Tablonun görünümü: ferah satırlar, açık başlık, çizgili satırlar, sadece yatay çizgiler, açık mavi seçim.
    // Designer'la yapılmış tablolara da uygulanabilir (Bayi ve Ürün listeleri).
    public static void TabloStili(GridView gv)
    {
        gv.OptionsSelection.EnableAppearanceFocusedCell = false;
        gv.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        gv.OptionsView.EnableAppearanceEvenRow = true;
        gv.RowHeight = Tema.TabloSatirYuksekligi;
        gv.ColumnPanelRowHeight = 38;

        Ayarla(gv.Appearance.Row, Yazi(10F), Tema.GovdeYazi);
        Ayarla(gv.Appearance.HeaderPanel, Tema.KalinYazi(10F), Tema.YardimciYazi, Tema.TabloBaslik);
        Ayarla(gv.Appearance.FooterPanel, Tema.KalinYazi(10F), Tema.KartBasligiYazi);
        Ayarla(gv.Appearance.EvenRow, null, null, Tema.TabloCiftSatir);
        Ayarla(gv.Appearance.FocusedRow, null, Tema.KartBasligiYazi, Tema.TabloSecili);
        Ayarla(gv.Appearance.SelectedRow, null, Tema.KartBasligiYazi, Tema.TabloSecili);
        Ayarla(gv.Appearance.HideSelectionRow, null, Tema.KartBasligiYazi, Tema.TabloSecili);
    }

    private static void Ayarla(AppearanceObject a, Font? yazi, Color? renk, Color? zemin = null)
    {
        if (yazi != null) { a.Font = yazi; a.Options.UseFont = true; }
        if (renk is Color r) { a.ForeColor = r; a.Options.UseForeColor = true; }
        if (zemin is Color z) { a.BackColor = z; a.Options.UseBackColor = true; }
    }

    // Sütun ekler. bicim: "N2" (sayı) veya "dd.MM.yyyy" (tarih). toplam: Alt satırda bu sütunun toplamı.
    // Sayı sütunları (tutar, miktar) sağa hizalanır: basamaklar alt alta gelir, okumak kolaylaşır.
    public static void Sutun(GridView gv, string alan, string baslik, string? bicim = null, bool tarihMi = false, bool toplam = false)
    {
        var s = gv.Columns.AddVisible(alan, baslik);
        if (bicim is not null)
        {
            s.DisplayFormat.FormatType = tarihMi ? FormatType.DateTime : FormatType.Numeric;
            s.DisplayFormat.FormatString = bicim;
            if (!tarihMi)
            {
                s.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
                s.AppearanceCell.Options.UseTextOptions = true;
                s.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
                s.AppearanceHeader.Options.UseTextOptions = true;
            }
        }
        if (toplam) s.Summary.Add(SummaryItemType.Sum, alan, "{0:" + (bicim ?? "N2") + "}");
    }

    // Eksi tutarlar kırmızı yazılsın (masraf, çıkış...).
    public static void EksiKirmizi(GridView gv, string alan)
    {
        gv.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == alan && e.CellValue is decimal d && d < 0)
            {
                e.Appearance.ForeColor = Kirmizi;
                e.Appearance.Options.UseForeColor = true;
            }
        };
    }

    // ---------- ROZETLER (renkli hap etiketler) ----------

    // Sık kullanılan durum yazılarının renkleri. Bilinmeyen yazı gri rozetle gösterilir.
    public static (Color Zemin, Color Yazi) DurumRengi(string? durum)
    {
        string d = (durum ?? "").Trim().ToLower(new System.Globalization.CultureInfo("tr-TR"));
        if (d.Length == 0) return (Tema.GriAcik, Tema.GovdeYazi);
        if (d.Contains("iptal") || d.Contains("tükendi") || d.Contains("vadesi geç") || d.Contains("riskli") || d.Contains("yüksek") || d.Contains("pasif"))
            return (Tema.KirmiziAcik, Tema.Kirmizi);
        if (d.Contains("bekle") || d.Contains("kritik") || d.Contains("orta") || d.Contains("kısmi"))
            return (Tema.TuruncuAcik, Tema.Turuncu);
        if (d.Contains("onay"))
            return (Tema.MaviAcik, Tema.VurguKoyu);
        if (d.Contains("sevk") || d.Contains("yolda"))
            return (Tema.TurkuazAcik, Tema.Turkuaz);
        if (d.Contains("teslim") || d.Contains("ödendi") || d.Contains("tamam") || d.Contains("yeterli") || d.Contains("aktif") || d.Contains("düşük"))
            return (Tema.YesilAcik, Tema.Yesil);
        return (Tema.GriAcik, Tema.GovdeYazi);
    }

    // Bir sütundaki değerleri yuvarlak köşeli renkli rozet olarak çizer. renk: Değere göre renk (varsayılan: DurumRengi).
    public static void Rozet(GridView gv, string alan, Func<string?, (Color Zemin, Color Yazi)>? renk = null)
    {
        renk ??= DurumRengi;
        gv.CustomDrawCell += (_, e) =>
        {
            if (e.Column.FieldName != alan) return;
            RozetCiz(e, renk);
        };
    }

    // Tek bir hücreyi yuvarlak köşeli renkli rozet olarak çizer.
    private static void RozetCiz(DevExpress.XtraGrid.Views.Base.RowCellCustomDrawEventArgs e, Func<string?, (Color Zemin, Color Yazi)> renk)
    {
        string metin = e.DisplayText ?? "";
        if (metin.Length == 0) return;

        // Önce hücrenin normal zeminini çiz (seçili satır rengi vb. korunur).
        e.Appearance.DrawBackground(e.Cache, e.Bounds);

        var (zemin, yazi) = renk(metin);
        using var font = Tema.KalinYazi(9F);
        var olcu = e.Cache.CalcTextSize(metin, font);
        int yatay = (int)(10 * e.Cache.Graphics.DpiX / 96F), dikey = (int)(3 * e.Cache.Graphics.DpiY / 96F);
        int gen = (int)olcu.Width + yatay * 2, yuk = (int)olcu.Height + dikey * 2;
        var kutu = new Rectangle(e.Bounds.X + 6, e.Bounds.Y + (e.Bounds.Height - yuk) / 2, Math.Min(gen, e.Bounds.Width - 8), yuk);

        var g = e.Cache.Graphics;
        var eski = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var yol = YuvarlakDikdortgen(kutu, yuk / 2))
        using (var firca = new SolidBrush(zemin))
            g.FillPath(firca, yol);
        g.SmoothingMode = eski;

        using var yaziFirca = new SolidBrush(yazi);
        using var bicim = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(metin, font, yaziFirca, kutu, bicim);
        e.Handled = true;
    }

    private static GraphicsPath YuvarlakDikdortgen(Rectangle r, int yaricap)
    {
        int cap = Math.Max(1, Math.Min(yaricap * 2, Math.Min(r.Width, r.Height)));
        var yol = new GraphicsPath();
        yol.AddArc(r.X, r.Y, cap, cap, 180, 90);
        yol.AddArc(r.Right - cap, r.Y, cap, cap, 270, 90);
        yol.AddArc(r.Right - cap, r.Bottom - cap, cap, cap, 0, 90);
        yol.AddArc(r.X, r.Bottom - cap, cap, cap, 90, 90);
        yol.CloseFigure();
        return yol;
    }

    // ---------- ORTAK GÜZELLEŞTİRİCİ ----------
    // Ekran/pencere yüklenirken (TemelKontrol / TemelForm) bir kez çalışır; Designer'la çizilmiş ekranlar dahil:
    //   - Rengi ayarlanmamış düğmeler yazısına göre Birincil / İkincil / Tehlike rengini alır.
    //   - Tüm tablolar ortak stili alır: ferah satır, sağa hizalı sayılar, "Durum" sütunlarında renkli rozet.
    // Olay bağlantılarına (Click, RowStyle...) dokunmaz; sadece görünümü değiştirir.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, object> _islenenler = new();

    public static void Guzellestir(Control kok)
    {
        foreach (var c in AltKontroller(kok))
        {
            if (_islenenler.TryGetValue(c, out _)) continue;
            switch (c)
            {
                case SimpleButton b when !b.Appearance.Options.UseBackColor:
                    _islenenler.Add(c, true);
                    DugmeRengi(b, TurTahmini(b.Text));
                    if (TurTahmini(b.Text) == DugmeTuru.Birincil) { b.Appearance.Font = Tema.KalinYazi(b.Appearance.Font?.Size ?? 10F); b.Appearance.Options.UseFont = true; }
                    b.Cursor = Cursors.Hand;
                    break;
                case GridControl g:
                    _islenenler.Add(c, true);
                    foreach (var gv in g.ViewCollection.OfType<GridView>())
                        TabloyuGuzellestir(gv);
                    break;
            }
        }
    }

    // Bir tabloya ortak stili uygular (Gorunum.Tablo ile yapılmamış tablolar için de).
    public static void TabloyuGuzellestir(GridView gv)
    {
        if (_islenenler.TryGetValue(gv, out _)) return;
        _islenenler.Add(gv, true);
        TabloStili(gv);

        // Sayı sütunları (tutar, miktar) sağa hizalı: Sütunun veri türü ancak veri bağlanınca belli olur, o yüzden hücre çizilirken bakılır.
        gv.RowCellDefaultAlignment += (_, e) =>
        {
            if (!SayiMi(e.Column.ColumnType)) return;
            e.HorzAlignment = HorzAlignment.Far;
            if (e.Column.AppearanceHeader.TextOptions.HAlignment != HorzAlignment.Far)
            {
                e.Column.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
                e.Column.AppearanceHeader.Options.UseTextOptions = true;
            }
        };

        // "Durum" / "Stok Durumu" gibi sütunlar renkli rozet olarak çizilir.
        gv.CustomDrawCell += (_, e) =>
        {
            if (e.Handled || !DurumSutunuMu(e.Column)) return;
            RozetCiz(e, DurumRengi);
        };
    }

    private static bool SayiMi(Type? t)
    {
        t = t is null ? null : Nullable.GetUnderlyingType(t) ?? t;
        return t == typeof(decimal) || t == typeof(int) || t == typeof(long) || t == typeof(double) || t == typeof(float) || t == typeof(short);
    }

    private static bool DurumSutunuMu(DevExpress.XtraGrid.Columns.GridColumn s) =>
        (s.FieldName.EndsWith("Durum") || s.FieldName.EndsWith("Durumu") || s.Caption.Contains("Durum"))
        && (s.ColumnType == typeof(string) || s.ColumnType.IsEnum || Nullable.GetUnderlyingType(s.ColumnType)?.IsEnum == true);

    private static IEnumerable<Control> AltKontroller(Control kok)
    {
        foreach (Control c in kok.Controls)
        {
            yield return c;
            foreach (var alt in AltKontroller(c)) yield return alt;
        }
    }

    // ---------- ARAÇ ÇUBUĞU (sarılan) ----------
    // Designer'la mutlak konumlarla dizilmiş bir üst çubuğu, sığmayan öğesi alt satıra geçen bir akışa çevirir.
    // Kontroller aynı nesneler olarak kalır (olayları, isimleri değişmez); sadece yerleri değişir.
    // Gizli (Visible = false) öğeler yer kaplamaz. Panelin yüksekliği satır sayısına göre kendiliğinden ayarlanır.
    public static FlowLayoutPanel AracCubugu(Control panel, params Control[] sira)
    {
        var akis = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Padding = new Padding(10, 6, 10, 6), BackColor = Color.Transparent };
        foreach (var c in sira)
        {
            c.Parent?.Controls.Remove(c);
            if (c is SimpleButton b)
            {
                b.AutoSize = true;
                b.MinimumSize = new Size(b.Width, b.Height);
                b.Padding = Tema.DugmeIcBosluk;
                b.Margin = new Padding(0, 6, 8, 6);
            }
            else if (c is LabelControl l)
            {
                l.AutoSizeMode = LabelAutoSizeMode.Default;
                l.Margin = new Padding(0, 0, 10, 0);
                l.Padding = new Padding(0, 12, 0, 0);   // Düğmelerin yazısıyla aynı hizaya gelsin
            }
            else
            {
                c.Margin = new Padding(0, 10, 12, 6);
            }
            akis.Controls.Add(c);
        }
        panel.Controls.Add(akis);
        akis.BringToFront();

        void Yukseklik()
        {
            int h = AkisYuksekligi(akis);
            if (h > 0 && Math.Abs(panel.Height - h) > 1) panel.Height = h;
        }
        akis.SizeChanged += (_, _) => Yukseklik();
        akis.Layout += (_, _) => Yukseklik();
        return akis;
    }

    // Akış panelinin, şu anki genişliğinde içeriğini kaç satıra sarıp ne kadar yükseklik isteyeceğini hesaplar.
    // (FlowLayoutPanel.GetPreferredSize tablo içinde her öğeyi ayrı satır sayabiliyor; bu hesap güvenilir.)
    public static int AkisYuksekligi(FlowLayoutPanel akis)
    {
        if (akis.Controls.Count == 0 || akis.Width <= 0) return 0;
        int genislik = akis.ClientSize.Width - akis.Padding.Horizontal;
        int yukseklik = akis.Padding.Vertical, satirGenisligi = 0, satirYuksekligi = 0;
        foreach (Control c in akis.Controls)
        {
            if (!c.Visible && c.Parent?.Visible == true) continue;
            var boyut = c.AutoSize ? c.GetPreferredSize(Size.Empty) : c.Size;
            boyut = new Size(Math.Max(boyut.Width, c.MinimumSize.Width), Math.Max(boyut.Height, c.MinimumSize.Height));
            int w = boyut.Width + c.Margin.Horizontal, h = boyut.Height + c.Margin.Vertical;
            if (satirGenisligi > 0 && satirGenisligi + w > genislik)
            {
                yukseklik += satirYuksekligi;
                satirGenisligi = 0;
                satirYuksekligi = 0;
            }
            satirGenisligi += w;
            satirYuksekligi = Math.Max(satirYuksekligi, h);
        }
        return yukseklik + satirYuksekligi;
    }

    // Penceredeki bir satırı (etiket + kutu) gizler, altındakileri yukarı kaydırır ve pencereyi kısaltır; boşluk kalmaz.
    public static void SatiriGizle(Form form, Control etiket, Control kutu, Control sonrakiKutu)
    {
        int fark = sonrakiKutu.Top - kutu.Top;
        int sinir = kutu.Bottom;
        etiket.Visible = kutu.Visible = false;
        foreach (Control c in form.Controls)
            if (c.Top >= sinir) c.Top -= fark;
        form.ClientSize = new Size(form.ClientSize.Width, form.ClientSize.Height - fark);
    }

    // Tablonun ekranda görünen halini (sütun sırası, filtre, sıralama, alt toplamlar) .xlsx dosyasına yazar.
    // Kendi Excel yazıcımız (BasitExcel) kullanılır; dosyada yalnızca listenin sayfası bulunur.
    public static void ExceleYaz(GridControl grid, string dosyaYolu, string sayfaAdi)
    {
        var gv = (GridView)grid.MainView;
        var sutunlar = gv.VisibleColumns.Cast<GridColumn>().ToList();

        // Sayı, tarih ve evet/hayır olduğu gibi; diğerleri (metin, enum, seçim listesi) ekranda göründüğü yazıyla.
        object? Deger(int satir, GridColumn s) => gv.GetRowCellValue(satir, s) switch
        {
            null or DBNull => null,
            Enum => gv.GetRowCellDisplayText(satir, s),
            decimal or double or float or DateTime or bool => gv.GetRowCellValue(satir, s),
            int or long or short or byte when s.ColumnEdit is null => gv.GetRowCellValue(satir, s),
            _ => gv.GetRowCellDisplayText(satir, s)
        };

        // DataRowCount: Filtre uygulandıysa sadece görünen satırlar.
        var satirlar = Enumerable.Range(0, gv.DataRowCount)
            .Select(i => (IReadOnlyList<object?>)sutunlar.Select(s => Deger(i, s)).ToList());
        var toplamlar = sutunlar
            .Select(s => gv.OptionsView.ShowFooter && s.SummaryItem.SummaryType == DevExpress.Data.SummaryItemType.Sum ? s.SummaryItem.SummaryValue : null)
            .ToList();

        File.WriteAllBytes(dosyaYolu, BayiAI.Business.Aktarim.BasitExcel.TabloYaz(
            sayfaAdi, sutunlar.Select(s => s.GetTextCaption()).ToList(), satirlar.ToList(), toplamlar));
    }

    // Tabloyu Excel'e aktarır. Kayıt penceresi açar; dosya açıksa anlaşılır hata verir.
    public static void ExcelAktar(Control sahip, GridControl grid, string dosyaOneki)
    {
        using var kaydet = new SaveFileDialog
        {
            Filter = "Excel dosyası (*.xlsx)|*.xlsx",
            FileName = $"{dosyaOneki}_{DateTime.Now:yyyyMMdd}.xlsx"
        };
        if (kaydet.ShowDialog(sahip.FindForm()) != DialogResult.OK) return;
        try
        {
            ExceleYaz(grid, kaydet.FileName, dosyaOneki);
            XtraMessageBox.Show(sahip.FindForm(), "Liste Excel'e aktarıldı:\n" + kaydet.FileName, "Bilgi",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(sahip.FindForm(), "Excel dosyası yazılamadı (dosya açık olabilir):\n" + ex.GetBaseException().Message,
                                "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
