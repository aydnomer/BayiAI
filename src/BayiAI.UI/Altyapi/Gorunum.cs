using DevExpress.Data;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace BayiAI.UI.Altyapi;

// Kodla kurulan ekranların ortak görsel parçaları: buton, etiket, değer kutusu, grup, tablo, sütun.
// Hepsi aynı yazı tipini ve ölçüleri kullanır; böylece ekranlar birbirine benzer görünür.
public static class Gorunum
{
    public static readonly Color SonukYazi = Color.FromArgb(110, 110, 110);
    public static readonly Color Vurgu = Color.FromArgb(45, 95, 160);
    public static readonly Color Kirmizi = Color.Firebrick;
    public static readonly Color Yesil = Color.FromArgb(30, 120, 60);

    public static Font Yazi(float boyut = 10F, FontStyle stil = FontStyle.Regular) => new("Segoe UI", boyut, stil);

    public static SimpleButton Buton(string metin, EventHandler tikla, int genislik = 130)
    {
        var b = new SimpleButton { Text = metin, Size = new Size(genislik, 34), Margin = new Padding(0, 9, 8, 0) };
        b.Appearance.Font = Yazi(10F);
        b.Appearance.Options.UseFont = true;
        b.Click += tikla;
        return b;
    }

    public static LabelControl Etiket(string metin, float boyut = 10F, FontStyle stil = FontStyle.Regular, Color? renk = null)
    {
        var lbl = new LabelControl { Text = metin, AutoSizeMode = LabelAutoSizeMode.None, Dock = DockStyle.Fill, AutoEllipsis = true };
        lbl.Appearance.Font = Yazi(boyut, stil);
        lbl.Appearance.Options.UseFont = true;
        lbl.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        lbl.Appearance.Options.UseTextOptions = true;
        if (renk is Color r)
        {
            lbl.Appearance.ForeColor = r;
            lbl.Appearance.Options.UseForeColor = true;
        }
        return lbl;
    }

    // Ekranın sol üstündeki büyük başlık (genişliği yazıya göre).
    public static LabelControl Baslik(string metin)
    {
        var lbl = Etiket(metin, 18F, FontStyle.Bold);
        lbl.AutoSizeMode = LabelAutoSizeMode.Horizontal;
        lbl.Dock = DockStyle.None;
        lbl.Margin = new Padding(6, 10, 24, 0);
        return lbl;
    }

    // Filtre çubuğundaki küçük etiket ("Başlangıç", "Bitiş"...).
    public static LabelControl FiltreEtiketi(string metin)
    {
        var lbl = Etiket(metin, 10F);
        lbl.AutoSizeMode = LabelAutoSizeMode.Horizontal;
        lbl.Dock = DockStyle.None;
        lbl.Margin = new Padding(0, 17, 6, 0);
        return lbl;
    }

    // Üst çubuktaki tarih kutusu.
    public static DateEdit TarihKutusu(DateTime deger)
    {
        var d = new DateEdit { Width = 130, Margin = new Padding(0, 13, 12, 0), EditValue = deger };
        d.Properties.Appearance.Font = Yazi(10F);
        d.Properties.Appearance.Options.UseFont = true;
        return d;
    }

    // Başlık + büyük değer kutusu. deger: Sonradan doldurulacak etiket dışarı verilir.
    public static Control Kutu(string baslik, out LabelControl deger)
    {
        var panel = new PanelControl { Dock = DockStyle.Fill, Margin = new Padding(6) };
        var ic = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, Padding = new Padding(12, 8, 12, 8), BackColor = Color.Transparent };
        ic.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        ic.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        deger = Etiket("-", 22F, FontStyle.Bold);
        ic.Controls.Add(Etiket(baslik, 11.5F, FontStyle.Bold, SonukYazi), 0, 0);
        ic.Controls.Add(deger, 0, 1);
        panel.Controls.Add(ic);
        return panel;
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

    public static GroupControl Grup(string baslik, Control icerik)
    {
        var grup = new GroupControl { Text = baslik, Dock = DockStyle.Fill, Margin = new Padding(6) };
        grup.AppearanceCaption.Font = Yazi(11F, FontStyle.Bold);
        grup.AppearanceCaption.Options.UseFont = true;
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
        gv.OptionsBehavior.Editable = false;
        gv.OptionsView.ShowGroupPanel = false;
        gv.OptionsView.ShowIndicator = false;
        gv.OptionsView.ColumnAutoWidth = true;
        gv.OptionsView.ShowFooter = altToplam;
        gv.OptionsFind.AlwaysVisible = aramaKutusu;
        gv.OptionsSelection.EnableAppearanceFocusedCell = false;
        gv.Appearance.Row.Font = Yazi(10F);
        gv.Appearance.Row.Options.UseFont = true;
        gv.Appearance.HeaderPanel.Font = Yazi(10F, FontStyle.Bold);
        gv.Appearance.HeaderPanel.Options.UseFont = true;
        gv.Appearance.FooterPanel.Font = Yazi(10F, FontStyle.Bold);
        gv.Appearance.FooterPanel.Options.UseFont = true;
        gv.RowHeight = 26;
        return (grid, gv);
    }

    // Sütun ekler. bicim: "N2" (sayı) veya "dd.MM.yyyy" (tarih). toplam: Alt satırda bu sütunun toplamı.
    public static void Sutun(GridView gv, string alan, string baslik, string? bicim = null, bool tarihMi = false, bool toplam = false)
    {
        var s = gv.Columns.AddVisible(alan, baslik);
        if (bicim is not null)
        {
            s.DisplayFormat.FormatType = tarihMi ? DevExpress.Utils.FormatType.DateTime : DevExpress.Utils.FormatType.Numeric;
            s.DisplayFormat.FormatString = bicim;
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
            grid.ExportToXlsx(kaydet.FileName);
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
